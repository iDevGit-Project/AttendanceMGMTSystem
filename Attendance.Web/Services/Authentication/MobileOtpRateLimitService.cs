using Attendance.Data.Conext;
using Attendance.Data.Security;
using Attendance.Web.Services.Authentication.Models.Otp;
using Attendance.Web.Services.DateTimes;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Options;
using System.Data;

namespace Attendance.Web.Services.Authentication
{
    public sealed class MobileOtpRateLimitService
        : IMobileOtpRateLimitService
    {
        private readonly ApplicationDbContext _db;

        private readonly IMobilePhoneNormalizer _phoneNormalizer;

        private readonly IMobileOtpCryptographicService _crypto;

        private readonly IDateTimeService _dateTimeService;

        private readonly MobileOtpSettings _settings;

        private readonly ILogger<MobileOtpRateLimitService> _logger;

        private const int LockTimeoutMilliseconds = 5000;

        public MobileOtpRateLimitService(
            ApplicationDbContext db,
            IMobilePhoneNormalizer phoneNormalizer,
            IMobileOtpCryptographicService crypto,
            IDateTimeService dateTimeService,
            IOptions<MobileOtpSettings> settings,
            ILogger<MobileOtpRateLimitService> logger)
        {
            _db = db;

            _phoneNormalizer = phoneNormalizer;

            _crypto = crypto;

            _dateTimeService = dateTimeService;

            _settings = settings.Value;

            _logger = logger;
        }

        // =====================================================
        // Reserve OTP Operation
        // =====================================================

        public async Task<MobileOtpRateLimitResult> ReserveAsync(
            MobileOtpRateLimitKind kind,
            string normalizedPhoneNumber,
            string requestIp,
            CancellationToken cancellationToken = default)
        {
            if (kind != MobileOtpRateLimitKind.Request &&
                kind != MobileOtpRateLimitKind.Verification)
            {
                return MobileOtpRateLimitResult.Rejected(
                    MobileOtpRateLimitStatus.InvalidInput);
            }

            if (!_phoneNormalizer.IsValidNormalizedPhoneNumber(
                    normalizedPhoneNumber) ||
                !MobileOtpClientInput.TryNormalizeIp(
                    requestIp,
                    out var normalizedIp))
            {
                return MobileOtpRateLimitResult.Rejected(
                    MobileOtpRateLimitStatus.InvalidInput);
            }

            MobileOtpRateLimitEntry? entry = null;

            try
            {
                // =============================================
                // Transaction Safety
                // =============================================

                if (!_db.Database.IsSqlServer() ||
                    _db.ChangeTracker.HasChanges() ||
                    _db.Database.CurrentTransaction != null ||
                    System.Transactions.Transaction.Current != null ||
                    _db.Database.CreateExecutionStrategy().RetriesOnFailure)
                {
                    return MobileOtpRateLimitResult.Rejected(
                        MobileOtpRateLimitStatus.StorageUnavailable);
                }

                var phoneHash =
                    _crypto.ComputePhoneNumberHash(
                        normalizedPhoneNumber);

                var operation = (byte)kind;

                var isRequest =
                    kind == MobileOtpRateLimitKind.Request;

                var windowMinutes = isRequest
                    ? _settings.RequestWindowMinutes
                    : _settings.VerificationWindowMinutes;

                var phoneLimit = isRequest
                    ? _settings.MaxRequestsPerPhone
                    : _settings.MaxFailedVerificationsPerPhone;

                var ipLimit = isRequest
                    ? _settings.MaxRequestsPerIp
                    : _settings.MaxFailedVerificationsPerIp;

                if (windowMinutes < 1 ||
                    phoneLimit < 1 ||
                    ipLimit < 1)
                {
                    return MobileOtpRateLimitResult.Rejected(
                        MobileOtpRateLimitStatus.StorageUnavailable);
                }

                // =============================================
                // Begin Transaction
                // =============================================

                await using var transaction =
                    await _db.Database.BeginTransactionAsync(
                        IsolationLevel.ReadCommitted,
                        cancellationToken);

                // =============================================
                // Acquire Locks In Consistent Order
                // =============================================

                var ipLock =
                    $"Attendance:MobileOtp:{operation}:IP:{normalizedIp}";

                var phoneLock =
                    $"Attendance:MobileOtp:{operation}:Phone:{phoneHash}";

                if (!await AcquireLockAsync(
                        transaction,
                        ipLock,
                        cancellationToken))
                {
                    return MobileOtpRateLimitResult.Rejected(
                        MobileOtpRateLimitStatus.StorageUnavailable);
                }

                if (!await AcquireLockAsync(
                        transaction,
                        phoneLock,
                        cancellationToken))
                {
                    return MobileOtpRateLimitResult.Rejected(
                        MobileOtpRateLimitStatus.StorageUnavailable);
                }

                // =============================================
                // Current UTC Time
                // =============================================

                var nowUtc = _dateTimeService.UtcNow;

                var windowStartUtc =
                    nowUtc.AddMinutes(-windowMinutes);

                // =============================================
                // Base Query
                // =============================================

                var allEntries = _db.MobileOtpRateLimitEntries
                    .AsNoTracking()
                    .Where(x => x.Kind == operation);

                var recentEntries = allEntries
                    .Where(x => x.CreatedAtUtc > windowStartUtc);

                if (!isRequest)
                {
                    // Pending operations count as failed until
                    // authentication has been committed successfully.

                    recentEntries = recentEntries
                        .Where(x => !x.Succeeded);
                }

                // =============================================
                // IP Rate Limit
                // =============================================

                var ipEntries = await recentEntries
                    .Where(x => x.RequestIp == normalizedIp)
                    .OrderByDescending(x => x.CreatedAtUtc)
                    .Select(x => x.CreatedAtUtc)
                    .Take(ipLimit)
                    .ToListAsync(cancellationToken);

                if (ipEntries.Count >= ipLimit)
                {
                    var retryAfter = CalculateRetryAfter(
                        ipEntries.Min()
                            .AddMinutes(windowMinutes),
                        nowUtc);

                    return MobileOtpRateLimitResult.Rejected(
                        MobileOtpRateLimitStatus.IpLimitExceeded,
                        retryAfter);
                }

                // =============================================
                // Phone Rate Limit
                // =============================================

                var phoneEntries = await recentEntries
                    .Where(x => x.PhoneNumberHash == phoneHash)
                    .OrderByDescending(x => x.CreatedAtUtc)
                    .Select(x => x.CreatedAtUtc)
                    .Take(phoneLimit)
                    .ToListAsync(cancellationToken);

                if (phoneEntries.Count >= phoneLimit)
                {
                    var retryAfter = CalculateRetryAfter(
                        phoneEntries.Min()
                            .AddMinutes(windowMinutes),
                        nowUtc);

                    return MobileOtpRateLimitResult.Rejected(
                        MobileOtpRateLimitStatus.PhoneLimitExceeded,
                        retryAfter);
                }

                // =============================================
                // Resend Cooldown
                // =============================================

                if (isRequest)
                {
                    var cooldownStartUtc =
                        nowUtc.AddSeconds(
                            -_settings.ResendIntervalSeconds);

                    var lastRequestAtUtc = await allEntries
                        .Where(x =>
                            x.PhoneNumberHash == phoneHash &&
                            x.CreatedAtUtc > cooldownStartUtc)
                        .OrderByDescending(x => x.CreatedAtUtc)
                        .Select(x => (DateTime?)x.CreatedAtUtc)
                        .FirstOrDefaultAsync(cancellationToken);

                    if (lastRequestAtUtc.HasValue)
                    {
                        var retryAfter = CalculateRetryAfter(
                            lastRequestAtUtc.Value.AddSeconds(
                                _settings.ResendIntervalSeconds),
                            nowUtc);

                        return MobileOtpRateLimitResult.Rejected(
                            MobileOtpRateLimitStatus.ResendCooldownActive,
                            retryAfter);
                    }
                }

                // =============================================
                // Reserve Operation Before Execution
                // =============================================

                entry = new MobileOtpRateLimitEntry
                {
                    Kind = operation,

                    PhoneNumberHash = phoneHash,

                    RequestIp = normalizedIp,

                    CreatedAtUtc = nowUtc,

                    Succeeded = false
                };

                _db.MobileOtpRateLimitEntries.Add(entry);

                await _db.SaveChangesAsync(
                    cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();

                await transaction.CommitAsync(
                    CancellationToken.None);

                return MobileOtpRateLimitResult.Allowed(
                    entry.Id);
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    "[Attendance-Mobile] OTP rate limit storage failure. " +
                    "ExceptionType: {ExceptionType}",
                    ex.GetType().Name);

                return MobileOtpRateLimitResult.Rejected(
                    MobileOtpRateLimitStatus.StorageUnavailable);
            }
            finally
            {
                if (entry != null)
                {
                    _db.Entry(entry).State =
                        EntityState.Detached;
                }
            }
        }

        // =====================================================
        // Mark Successful Verification
        // =====================================================

        public async Task MarkVerificationSucceededAsync(
            long entryId,
            CancellationToken cancellationToken = default)
        {
            if (entryId <= 0)
            {
                return;
            }

            try
            {
                await _db.MobileOtpRateLimitEntries
                    .Where(x =>
                        x.Id == entryId &&
                        x.Kind ==
                            (byte)MobileOtpRateLimitKind.Verification &&
                        !x.Succeeded)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(x => x.Succeeded, true),
                        cancellationToken);
            }
            catch (Exception ex)
            {
                // Authentication has already been committed.
                // Keep the reservation counted conservatively.

                _logger.LogWarning(
                    "[Attendance-Mobile] OTP verification rate entry " +
                    "could not be marked successful. " +
                    "ExceptionType: {ExceptionType}",
                    ex.GetType().Name);
            }
        }

        // =====================================================
        // SQL Server Application Lock
        // =====================================================

        private async Task<bool> AcquireLockAsync(
            IDbContextTransaction transaction,
            string resource,
            CancellationToken cancellationToken)
        {
            var connection =
                _db.Database.GetDbConnection();

            await using var command =
                connection.CreateCommand();

            command.Transaction =
                transaction.GetDbTransaction();

            command.CommandType =
                CommandType.StoredProcedure;

            command.CommandText =
                "sys.sp_getapplock";

            command.CommandTimeout = 10;

            var resourceParameter =
                command.CreateParameter();

            resourceParameter.ParameterName = "@Resource";
            resourceParameter.DbType = DbType.String;
            resourceParameter.Size = 255;
            resourceParameter.Value = resource;

            command.Parameters.Add(resourceParameter);

            var modeParameter =
                command.CreateParameter();

            modeParameter.ParameterName = "@LockMode";
            modeParameter.DbType = DbType.String;
            modeParameter.Size = 32;
            modeParameter.Value = "Exclusive";

            command.Parameters.Add(modeParameter);

            var ownerParameter =
                command.CreateParameter();

            ownerParameter.ParameterName = "@LockOwner";
            ownerParameter.DbType = DbType.String;
            ownerParameter.Size = 32;
            ownerParameter.Value = "Transaction";

            command.Parameters.Add(ownerParameter);

            var timeoutParameter =
                command.CreateParameter();

            timeoutParameter.ParameterName = "@LockTimeout";
            timeoutParameter.DbType = DbType.Int32;
            timeoutParameter.Value = LockTimeoutMilliseconds;

            command.Parameters.Add(timeoutParameter);

            var principalParameter =
                command.CreateParameter();

            principalParameter.ParameterName = "@DbPrincipal";
            principalParameter.DbType = DbType.String;
            principalParameter.Size = 128;
            principalParameter.Value = "public";

            command.Parameters.Add(principalParameter);

            var returnParameter =
                command.CreateParameter();

            returnParameter.ParameterName = "@RETURN_VALUE";
            returnParameter.DbType = DbType.Int32;
            returnParameter.Direction =
                ParameterDirection.ReturnValue;

            command.Parameters.Add(returnParameter);

            await command.ExecuteNonQueryAsync(
                cancellationToken);

            return returnParameter.Value is int result &&
                   result >= 0;
        }

        // =====================================================
        // Calculate Retry After
        // =====================================================

        private static int CalculateRetryAfter(
            DateTime availableAtUtc,
            DateTime nowUtc)
        {
            var seconds =
                Math.Ceiling(
                    (availableAtUtc - nowUtc).TotalSeconds);

            return (int)Math.Clamp(
                seconds,
                1d,
                int.MaxValue);
        }
    }
}