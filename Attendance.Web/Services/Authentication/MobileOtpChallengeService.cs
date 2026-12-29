using Attendance.Data.Conext;
using Attendance.Data.Security;
using Attendance.Web.Services.Authentication.Models.Otp;
using Attendance.Web.Services.DateTimes;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using System.Data;
using System.Net;
using System.Net.Sockets;

namespace Attendance.Web.Services.Authentication
{
    public sealed class MobileOtpChallengeService
        : IMobileOtpChallengeService
    {
        private readonly ApplicationDbContext _db;

        private readonly IMobilePhoneNormalizer _phoneNormalizer;

        private readonly IMobileOtpCryptographicService _crypto;

        private readonly IMobileOtpRequestSecurityPolicy _securityPolicy;

        private readonly IMobileOtpRateLimitService _rateLimiter;

        private readonly IMobileOtpSmsDeliveryService _smsDelivery;

        private readonly IDateTimeService _dateTimeService;

        private readonly MobileOtpSettings _settings;

        private readonly ILogger<MobileOtpChallengeService> _logger;

        public MobileOtpChallengeService(
            ApplicationDbContext db,
            IMobilePhoneNormalizer phoneNormalizer,
            IMobileOtpCryptographicService crypto,
            IMobileOtpRequestSecurityPolicy securityPolicy,
            IMobileOtpRateLimitService rateLimiter,
            IMobileOtpSmsDeliveryService smsDelivery,
            IDateTimeService dateTimeService,
            IOptions<MobileOtpSettings> settings,
            ILogger<MobileOtpChallengeService> logger)
        {
            _db = db;

            _phoneNormalizer = phoneNormalizer;

            _crypto = crypto;

            _securityPolicy = securityPolicy;

            _rateLimiter = rateLimiter;

            _smsDelivery = smsDelivery;

            _dateTimeService = dateTimeService;

            _settings = settings.Value;

            _logger = logger;
        }

        // =====================================================
        // Request OTP Challenge
        // =====================================================

        public async Task<MobileOtpChallengeResult>
            RequestChallengeAsync(
                MobileOtpChallengeRequest request,
                CancellationToken cancellationToken = default)
        {
            // =============================================
            // 1. Validate Phone Number
            // =============================================

            if (request is null ||
                !_phoneNormalizer.TryNormalize(
                    request.PhoneNumber,
                    out var normalizedPhone))
            {
                return MobileOtpChallengeResult.Failed(
                    MobileOtpChallengeStatus.InvalidPhoneNumber);
            }

            // =============================================
            // 2. Validate Device Information
            // =============================================

            if (!MobileOtpClientInput.IsValidDeviceId(
                    request.DeviceId) ||
                !MobileOtpClientInput.IsValidMetadata(
                    request.DeviceName, 128) ||
                !MobileOtpClientInput.IsValidMetadata(
                    request.AppVersion, 32) ||
                !MobileOtpClientInput.IsValidMetadata(
                    request.UserAgent, 512))
            {
                return MobileOtpChallengeResult.Failed(
                    MobileOtpChallengeStatus.InvalidDeviceId);
            }

            // =============================================
            // 3. Validate Request IP
            // =============================================

            if (!MobileOtpClientInput.TryNormalizeIp(
                    request.RequestIp,
                    out var normalizedIp))
            {
                return MobileOtpChallengeResult.Failed(
                    MobileOtpChallengeStatus.InvalidRequestIp);
            }

            PersistedOtpChallenge? challenge = null;

            var completed = false;

            try
            {
                // =========================================
                // 4. Reserve Request
                // =========================================

                var reservation =
                    await _rateLimiter.ReserveAsync(
                        MobileOtpRateLimitKind.Request,
                        normalizedPhone,
                        normalizedIp,
                        cancellationToken);

                if (!reservation.IsAllowed)
                {
                    return MapRateLimitFailure(reservation);
                }

                // =========================================
                // 5. Evaluate Account Security Policy
                // =========================================

                var securityResult =
                    await _securityPolicy.EvaluateAsync(
                        normalizedPhone,
                        cancellationToken);

                string? userId = null;

                if (securityResult.IsSuccess)
                {
                    if (string.IsNullOrWhiteSpace(
                            securityResult.UserId) ||
                        securityResult.UserId.Length > 450)
                    {
                        return MobileOtpChallengeResult.Failed(
                            MobileOtpChallengeStatus.InternalError);
                    }

                    userId = securityResult.UserId;
                }
                else if (!CanCreateNonAuthenticatingChallenge(
                             securityResult.Status))
                {
                    return MobileOtpChallengeResult.Failed(
                        securityResult.Status);
                }

                // =========================================
                // 6. Persist Pending Challenge
                // =========================================

                challenge =
                    await CreateAndPersistChallengeAsync(
                        normalizedPhone,
                        request.DeviceId,
                        normalizedIp,
                        userId,
                        cancellationToken);

                // =========================================
                // 7. Deliver OTP To Eligible User
                // =========================================

                if (userId != null)
                {
                    var deliveryResult =
                        await _smsDelivery.SendOtpAsync(
                            normalizedPhone,
                            challenge.OtpCode,
                            cancellationToken);

                    if (!deliveryResult.IsAccepted)
                    {
                        return MobileOtpChallengeResult.Failed(
                            MobileOtpChallengeStatus.SmsDeliveryFailed);
                    }
                }

                // =========================================
                // 8. Activate Challenge
                // =========================================

                var activated =
                    await ActivateChallengeAsync(
                        challenge.ChallengeId,
                        cancellationToken);

                if (!activated)
                {
                    return MobileOtpChallengeResult.Failed(
                        MobileOtpChallengeStatus.ChallengeConflict);
                }

                // =========================================
                // 9. Calculate Remaining Lifetime
                // =========================================

                var nowUtc = _dateTimeService.UtcNow;

                var expiresInSeconds =
                    (int)Math.Ceiling(
                        (challenge.ExpiresAtUtc - nowUtc)
                            .TotalSeconds);

                if (expiresInSeconds <= 0)
                {
                    return MobileOtpChallengeResult.Failed(
                        MobileOtpChallengeStatus.ChallengeExpired);
                }

                cancellationToken.ThrowIfCancellationRequested();

                // =========================================
                // 10. Return Challenge
                // =========================================

                var result =
                    MobileOtpChallengeResult.Succeeded(
                        challenge.ChallengeId,
                        challenge.ExpiresAtUtc,
                        expiresInSeconds,
                        _settings.ResendIntervalSeconds);

                completed = true;

                return result;
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (DbUpdateConcurrencyException)
            {
                return MobileOtpChallengeResult.Failed(
                    MobileOtpChallengeStatus.ChallengeConflict);
            }
            catch (DbUpdateException)
            {
                _logger.LogWarning(
                    "[Attendance-Mobile] OTP challenge database update failed.");

                return MobileOtpChallengeResult.Failed(
                    MobileOtpChallengeStatus.StorageFailure);
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    "[Attendance-Mobile] OTP request failed. " +
                    "ExceptionType: {ExceptionType}",
                    ex.GetType().Name);

                return MobileOtpChallengeResult.Failed(
                    MobileOtpChallengeStatus.InternalError);
            }
            finally
            {
                // =========================================
                // Revoke Incomplete Challenge
                // =========================================

                if (challenge != null && !completed)
                {
                    await RevokeChallengeAsync(
                        challenge.ChallengeId,
                        CancellationToken.None);
                }
            }
        }

        // =====================================================
        // Create and Persist OTP Challenge
        // =====================================================

        private async Task<PersistedOtpChallenge>
            CreateAndPersistChallengeAsync(
                string normalizedPhoneNumber,
                string deviceId,
                string normalizedRequestIp,
                string? userId,
                CancellationToken cancellationToken = default)
        {
            if (_db.ChangeTracker.HasChanges() ||
                _db.Database.CurrentTransaction != null ||
                System.Transactions.Transaction.Current != null ||
                _db.Database.CreateExecutionStrategy().RetriesOnFailure)
            {
                throw new InvalidOperationException(
                    "Invalid OTP transaction state.");
            }

            var challengeId =
                _crypto.GenerateChallengeId();

            var otpCode =
                _crypto.GenerateCode();

            var phoneHash =
                _crypto.ComputePhoneNumberHash(
                    normalizedPhoneNumber);

            var codeHash =
                _crypto.ComputeCodeHash(
                    challengeId,
                    otpCode);

            MobileOtpChallenge? entity = null;

            try
            {
                await using var transaction =
                    await _db.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable,
                        cancellationToken);

                var nowUtc =
                    _dateTimeService.UtcNow;

                var expiresAtUtc =
                    nowUtc.AddSeconds(
                        _settings.ExpirationSeconds);

                // =========================================
                // Revoke Previous Active Challenges
                // =========================================

                await _db.MobileOtpChallenges
                    .Where(x =>
                        x.PhoneNumberHash == phoneHash &&
                        x.DeviceId == deviceId &&
                        x.RevokedAtUtc == null &&
                        x.ConsumedAtUtc == null &&
                        x.ExpiresAtUtc > nowUtc)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(
                            x => x.RevokedAtUtc,
                            x => x.CreatedAtUtc > nowUtc
                                ? (DateTime?)x.CreatedAtUtc
                                : nowUtc),
                        cancellationToken);

                // =========================================
                // Create Pending Challenge
                // =========================================

                entity = new MobileOtpChallenge
                {
                    ChallengeId = challengeId,

                    UserId = userId,

                    PhoneNumberHash = phoneHash,

                    DeviceId = deviceId,

                    CodeHash = codeHash,

                    CreatedAtUtc = nowUtc,

                    ExpiresAtUtc = expiresAtUtc,

                    ActivatedAtUtc = null,

                    ConsumedAtUtc = null,

                    RevokedAtUtc = null,

                    FailedAttempts = 0,

                    MaxAttempts =
                        _settings.MaxVerificationAttempts,

                    RequestIp = normalizedRequestIp
                };

                _db.MobileOtpChallenges.Add(entity);

                await _db.SaveChangesAsync(
                    cancellationToken);

                cancellationToken.ThrowIfCancellationRequested();

                await transaction.CommitAsync(
                    CancellationToken.None);

                return new PersistedOtpChallenge(
                    challengeId,
                    otpCode,
                    expiresAtUtc);
            }
            finally
            {
                if (entity != null)
                {
                    _db.Entry(entity).State =
                        EntityState.Detached;
                }
            }
        }

        // =====================================================
        // Activate Challenge
        // =====================================================

        private async Task<bool> ActivateChallengeAsync(
            string challengeId,
            CancellationToken cancellationToken)
        {
            var nowUtc =
                _dateTimeService.UtcNow;

            var affectedRows =
                await _db.MobileOtpChallenges
                    .Where(x =>
                        x.ChallengeId == challengeId &&
                        x.ActivatedAtUtc == null &&
                        x.RevokedAtUtc == null &&
                        x.ConsumedAtUtc == null &&
                        x.CreatedAtUtc <= nowUtc &&
                        x.ExpiresAtUtc > nowUtc)
                    .ExecuteUpdateAsync(setters => setters
                        .SetProperty(
                            x => x.ActivatedAtUtc,
                            (DateTime?)nowUtc),
                        cancellationToken);

            return affectedRows == 1;
        }

        // =====================================================
        // Revoke Challenge
        // =====================================================

        public async Task<bool> RevokeChallengeAsync(
            string challengeId,
            CancellationToken cancellationToken = default)
        {
            if (!_crypto.IsValidChallengeId(challengeId))
            {
                return false;
            }

            try
            {
                var nowUtc =
                    _dateTimeService.UtcNow;

                var affectedRows =
                    await _db.MobileOtpChallenges
                        .Where(x =>
                            x.ChallengeId == challengeId &&
                            x.RevokedAtUtc == null &&
                            x.ConsumedAtUtc == null)
                        .ExecuteUpdateAsync(setters => setters
                            .SetProperty(
                                x => x.RevokedAtUtc,
                                x => x.CreatedAtUtc > nowUtc
                                    ? (DateTime?)x.CreatedAtUtc
                                    : nowUtc),
                            cancellationToken);

                return affectedRows == 1;
            }
            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex)
            {
                _logger.LogWarning(
                    "[Attendance-Mobile] Challenge revocation failed. " +
                    "ExceptionType: {ExceptionType}",
                    ex.GetType().Name);

                return false;
            }
        }

        // =====================================================
        // Non-Authenticating Challenge
        // =====================================================

        private static bool CanCreateNonAuthenticatingChallenge(
            MobileOtpChallengeStatus status)
        {
            return status is
                MobileOtpChallengeStatus.UserNotFound or
                MobileOtpChallengeStatus.UserInactive or
                MobileOtpChallengeStatus.UserLockedOut or
                MobileOtpChallengeStatus.UserNotAllowed or
                MobileOtpChallengeStatus.PhoneNumberNotConfirmed or
                MobileOtpChallengeStatus.AmbiguousPhoneNumber or
                MobileOtpChallengeStatus.AdditionalAuthenticationRequired;
        }

        // =====================================================
        // Map Rate Limit Failure
        // =====================================================

        private static MobileOtpChallengeResult MapRateLimitFailure(
            MobileOtpRateLimitResult result)
        {
            var status = result.Status switch
            {
                MobileOtpRateLimitStatus.ResendCooldownActive =>
                    MobileOtpChallengeStatus.ResendCooldownActive,

                MobileOtpRateLimitStatus.PhoneLimitExceeded =>
                    MobileOtpChallengeStatus.PhoneRequestLimitExceeded,

                MobileOtpRateLimitStatus.IpLimitExceeded =>
                    MobileOtpChallengeStatus.IpRequestLimitExceeded,

                MobileOtpRateLimitStatus.StorageUnavailable =>
                    MobileOtpChallengeStatus.StorageFailure,

                _ => MobileOtpChallengeStatus.InternalError
            };

            return MobileOtpChallengeResult.Failed(
                status,
                result.RetryAfterSeconds);
        }

        // =====================================================
        // Internal Persisted Challenge
        // =====================================================

        private sealed record PersistedOtpChallenge(
            string ChallengeId,
            string OtpCode,
            DateTime ExpiresAtUtc);
    }
}