using Attendance.Data.Conext;
using Attendance.Data.Security;
using Attendance.Web.Models.Api.Authentication;
using Attendance.Web.Services.Authentication.Models.Otp;
using Attendance.Web.Services.DateTimes;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Data.Common;
using System.Net;
using System.Net.Sockets;

namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.8 - OTP Verification Service
    ///
    /// Responsibilities:
    ///
    /// - Request validation
    /// - Challenge lookup
    /// - Expiration validation
    /// - Phone and device binding
    /// - Cryptographic OTP verification
    /// - Failed attempts management
    /// - Account security revalidation
    /// - Atomic challenge consumption
    /// - Transactional authentication integration
    ///
    /// Must not be exposed through a public endpoint
    /// until aggregate rate limiting is completed.
    /// </summary>
    public sealed class MobileOtpVerificationService
        : IMobileOtpVerificationService
    {
        // =====================================================
        // Constants
        // =====================================================

        private const int MaxDeviceIdLength = 128;

        private const int MaxDeviceNameLength = 128;

        private const int MaxAppVersionLength = 32;

        private const int MaxRequestIpLength = 64;

        private const int MaxUserAgentLength = 512;


        // =====================================================
        // Dependencies
        // =====================================================

        private readonly ApplicationDbContext _db;

        private readonly IMobilePhoneNormalizer
            _phoneNormalizer;

        private readonly IMobileOtpCryptographicService
            _cryptographicService;

        private readonly IMobileOtpRequestSecurityPolicy
            _securityPolicy;

        private readonly IDateTimeService
            _dateTimeService;

        private readonly ILogger<MobileOtpVerificationService>
            _logger;


        // =====================================================
        // Constructor
        // =====================================================

        public MobileOtpVerificationService(
            ApplicationDbContext db,
            IMobilePhoneNormalizer phoneNormalizer,
            IMobileOtpCryptographicService cryptographicService,
            IMobileOtpRequestSecurityPolicy securityPolicy,
            IDateTimeService dateTimeService,
            ILogger<MobileOtpVerificationService> logger)
        {
            ArgumentNullException.ThrowIfNull(db);
            ArgumentNullException.ThrowIfNull(phoneNormalizer);
            ArgumentNullException.ThrowIfNull(cryptographicService);
            ArgumentNullException.ThrowIfNull(securityPolicy);
            ArgumentNullException.ThrowIfNull(dateTimeService);
            ArgumentNullException.ThrowIfNull(logger);

            _db = db;

            _phoneNormalizer = phoneNormalizer;

            _cryptographicService = cryptographicService;

            _securityPolicy = securityPolicy;

            _dateTimeService = dateTimeService;

            _logger = logger;
        }


        // =====================================================
        // 1. Verify OTP Challenge
        // =====================================================

        public async Task<MobileOtpVerificationResult> VerifyAsync(
            MobileOtpVerificationRequest request,

            Func<
                ApplicationDbContext,
                MobileOtpVerifiedContext,
                CancellationToken,
                Task<AuthenticationResponseDto>
            > issueAuthenticationAsync,

            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            ArgumentNullException.ThrowIfNull(
                issueAuthenticationAsync
            );

            cancellationToken.ThrowIfCancellationRequested();


            // -------------------------------------------------
            // Validate Request
            // -------------------------------------------------

            var validationStatus = ValidateRequest(
                request,
                out var normalizedPhoneNumber,
                out var normalizedRequestIp
            );

            if (validationStatus != null)
            {
                return MobileOtpVerificationResult.Failed(
                    validationStatus.Value
                );
            }


            // -------------------------------------------------
            // Validate Database Context State
            //
            // The verification operation requires its own
            // clean unit of work.
            // -------------------------------------------------

            if (_db.ChangeTracker.HasChanges() ||

                _db.ChangeTracker
                    .Entries<MobileOtpChallenge>()
                    .Any() ||

                _db.Database.CurrentTransaction != null ||

                System.Transactions.Transaction.Current != null)
            {
                _logger.LogWarning(
                    "Mobile OTP verification rejected because " +
                    "the database context is not ready."
                );

                return MobileOtpVerificationResult.Failed(
                    MobileOtpVerificationStatus.StorageFailure
                );
            }


            // -------------------------------------------------
            // Execution Strategy Safety
            //
            // Do not automatically replay authentication
            // transactions until consistent retry handling
            // has been implemented.
            // -------------------------------------------------

            if (_db.Database
                .CreateExecutionStrategy()
                .RetriesOnFailure)
            {
                _logger.LogWarning(
                    "Mobile OTP verification requires " +
                    "transaction retry integration."
                );

                return MobileOtpVerificationResult.Failed(
                    MobileOtpVerificationStatus.StorageFailure
                );
            }


            MobileOtpChallenge? challenge = null;

            var transactionStarted = false;

            var transactionCommitted = false;


            try
            {
                // =============================================
                // 2. Begin Serializable Transaction
                // =============================================

                await using var transaction =
                    await _db.Database.BeginTransactionAsync(
                        IsolationLevel.Serializable,
                        cancellationToken
                    );

                transactionStarted = true;


                // =============================================
                // 3. Load Challenge with RowVersion Tracking
                // =============================================

                challenge = await _db.MobileOtpChallenges

                    .AsTracking()

                    .SingleOrDefaultAsync(
                        x => x.ChallengeId == request.ChallengeId,
                        cancellationToken
                    );


                if (challenge == null)
                {
                    return MobileOtpVerificationResult.Failed(
                        MobileOtpVerificationStatus.ChallengeNotFound
                    );
                }


                // -------------------------------------------------
                // Capture Current UTC Time
                // -------------------------------------------------

                var nowUtc = GetUtcNow();


                // =============================================
                // 4. Validate Challenge State
                // =============================================

                var challengeStatus =
                    ValidateChallengeState(
                        challenge,
                        nowUtc
                    );


                if (challengeStatus != null)
                {
                    return MobileOtpVerificationResult.Failed(
                        challengeStatus.Value
                    );
                }


                // =============================================
                // 5. Validate Device Binding
                // =============================================

                if (!string.Equals(
                    challenge.DeviceId,
                    request.DeviceId,
                    StringComparison.Ordinal))
                {
                    return MobileOtpVerificationResult.Failed(
                        MobileOtpVerificationStatus
                            .ChallengeDeviceMismatch
                    );
                }


                // =============================================
                // 6. Validate Phone Number Binding
                // =============================================

                var phoneNumberHash =
                    _cryptographicService.ComputePhoneNumberHash(
                        normalizedPhoneNumber
                    );


                if (!string.Equals(
                    challenge.PhoneNumberHash,
                    phoneNumberHash,
                    StringComparison.Ordinal))
                {
                    return MobileOtpVerificationResult.Failed(
                        MobileOtpVerificationStatus
                            .ChallengePhoneMismatch
                    );
                }


                // =============================================
                // 7. Cryptographic OTP Verification
                // =============================================

                var isCodeValid =
                    _cryptographicService.VerifyCodeHash(
                        challenge.ChallengeId,
                        request.Code,
                        challenge.CodeHash
                    );


                // =============================================
                // 8. Invalid OTP - Persist Failed Attempt
                // =============================================

                if (!isCodeValid)
                {
                    var failureUtc = GetUtcNow();

                    var failureState =
                        ValidateChallengeState(
                            challenge,
                            failureUtc
                        );

                    if (failureState != null)
                    {
                        return MobileOtpVerificationResult.Failed(
                            failureState.Value
                        );
                    }


                    var failureResult =
                        RegisterFailedAttempt(
                            challenge,
                            failureUtc
                        );


                    // -----------------------------------------
                    // Once the invalid OTP has been evaluated,
                    // persist the failed attempt independently
                    // of HTTP request cancellation.
                    // -----------------------------------------

                    await _db.SaveChangesAsync(
                        CancellationToken.None
                    );


                    await transaction.CommitAsync(
                        CancellationToken.None
                    );

                    transactionCommitted = true;


                    return failureResult;
                }


                // =============================================
                // 9. Reject Challenges without Valid Users
                // =============================================

                if (string.IsNullOrWhiteSpace(
                    challenge.UserId))
                {
                    RevokeChallenge(
                        challenge,
                        GetUtcNow()
                    );

                    await _db.SaveChangesAsync(
                        CancellationToken.None
                    );

                    await transaction.CommitAsync(
                        CancellationToken.None
                    );

                    transactionCommitted = true;

                    return MobileOtpVerificationResult.Failed(
                        MobileOtpVerificationStatus.UserNotFound
                    );
                }


                // =============================================
                // 10. Revalidate Account Security
                //
                // Account activity, lockout, roles,
                // confirmed phone and existing MFA policy.
                // =============================================

                var securityResult =
                    await _securityPolicy.EvaluateAsync(
                        normalizedPhoneNumber,
                        cancellationToken
                    );


                if (!securityResult.IsSuccess)
                {
                    // Infrastructure failures should not
                    // permanently revoke an otherwise
                    // potentially valid challenge.

                    if (securityResult.Status ==
                        MobileOtpChallengeStatus.InternalError ||

                        securityResult.Status ==
                        MobileOtpChallengeStatus.StorageFailure)
                    {
                        return MobileOtpVerificationResult.Failed(
                            MapSecurityStatus(
                                securityResult.Status
                            )
                        );
                    }


                    RevokeChallenge(
                        challenge,
                        GetUtcNow()
                    );


                    await _db.SaveChangesAsync(
                        CancellationToken.None
                    );


                    await transaction.CommitAsync(
                        CancellationToken.None
                    );

                    transactionCommitted = true;


                    return MobileOtpVerificationResult.Failed(
                        MapSecurityStatus(
                            securityResult.Status
                        )
                    );
                }


                // ---------------------------------------------
                // The verified phone number must still belong
                // to exactly the user assigned to the challenge.
                // ---------------------------------------------

                if (!string.Equals(
                    challenge.UserId,
                    securityResult.UserId,
                    StringComparison.Ordinal))
                {
                    RevokeChallenge(
                        challenge,
                        GetUtcNow()
                    );


                    await _db.SaveChangesAsync(
                        CancellationToken.None
                    );


                    await transaction.CommitAsync(
                        CancellationToken.None
                    );

                    transactionCommitted = true;


                    return MobileOtpVerificationResult.Failed(
                        MobileOtpVerificationStatus
                            .AccountSecurityChanged
                    );
                }


                // =============================================
                // 11. Final Expiration and State Validation
                // =============================================

                cancellationToken.ThrowIfCancellationRequested();

                nowUtc = GetUtcNow();

                challengeStatus =
                    ValidateChallengeState(
                        challenge,
                        nowUtc
                    );


                if (challengeStatus != null)
                {
                    return MobileOtpVerificationResult.Failed(
                        challengeStatus.Value
                    );
                }


                // =============================================
                // 12. Atomic Challenge Consumption
                //
                // The RowVersion concurrency token is applied
                // automatically through EF Core SaveChanges.
                // =============================================

                challenge.ConsumedAtUtc = nowUtc;


                await _db.SaveChangesAsync(
                    cancellationToken
                );


                // =============================================
                // 13. Create Verified Authentication Context
                //
                // No raw OTP or HMAC values are transferred.
                // =============================================

                var verifiedContext =
                    new MobileOtpVerifiedContext(
                        challenge.UserId!,
                        request.DeviceId,
                        request.DeviceName,
                        request.AppVersion,
                        normalizedRequestIp,
                        request.UserAgent,
                        nowUtc
                    );


                // =============================================
                // 14. Transactional Session and Token Issuance
                //
                // The shared future authentication issuer must
                // use this same ApplicationDbContext.
                //
                // It must save the mobile session and hashed
                // refresh token without committing the transaction.
                // =============================================

                var authentication =
                    await issueAuthenticationAsync(
                        _db,
                        verifiedContext,
                        cancellationToken
                    );


                // -------------------------------------------------
                // Ensure the issuer did not replace or commit
                // the existing transaction.
                // -------------------------------------------------

                if (_db.Database.CurrentTransaction?.TransactionId
                    != transaction.TransactionId)
                {
                    throw new InvalidOperationException(
                        "The authentication issuer did not " +
                        "preserve the existing transaction."
                    );
                }


                // -------------------------------------------------
                // All issuer database changes must be saved.
                // -------------------------------------------------

                if (_db.ChangeTracker.HasChanges())
                {
                    throw new InvalidOperationException(
                        "The authentication issuer contains " +
                        "unsaved database changes."
                    );
                }


                // -------------------------------------------------
                // Validate Authentication Response
                // -------------------------------------------------

                if (authentication == null ||

                    authentication.SessionId <= 0 ||

                    string.IsNullOrWhiteSpace(
                        authentication.AccessToken) ||

                    string.IsNullOrWhiteSpace(
                        authentication.RefreshToken))
                {
                    return MobileOtpVerificationResult.Failed(
                        MobileOtpVerificationStatus
                            .TokenIssuanceFailed
                    );
                }


                // =============================================
                // 15. Verify Persisted Mobile Session
                // =============================================

                var sessionExists =
                    await _db.UserSessions

                        .AsNoTracking()

                        .AnyAsync(
                            x =>
                                x.Id ==
                                    authentication.SessionId &&

                                x.UserId ==
                                    verifiedContext.UserId &&

                                x.ClientType == "Mobile" &&

                                x.DeviceId ==
                                    verifiedContext.DeviceId &&

                                x.IsSuccessLogin &&

                                x.IsOtpLogin &&

                                x.LogoutAtUtc == null,

                            cancellationToken
                        );


                if (!sessionExists)
                {
                    return MobileOtpVerificationResult.Failed(
                        MobileOtpVerificationStatus
                            .SessionCreationFailed
                    );
                }


                // =============================================
                // 16. Verify Persisted Refresh Token
                // =============================================

                var refreshTokenValidationUtc =
                    GetUtcNow();


                var refreshTokenExists =
                    await _db.UserRefreshTokens

                        .AsNoTracking()

                        .AnyAsync(
                            x =>
                                x.UserSessionId ==
                                    authentication.SessionId &&

                                x.RevokedAtUtc == null &&

                                x.ExpiresAtUtc >
                                    refreshTokenValidationUtc,

                            cancellationToken
                        );


                if (!refreshTokenExists)
                {
                    return MobileOtpVerificationResult.Failed(
                        MobileOtpVerificationStatus
                            .TokenIssuanceFailed
                    );
                }


                // =============================================
                // 17. Prepare Authentication Result
                // =============================================

                var successfulResult =
                    MobileOtpVerificationResult.Succeeded(
                        authentication
                    );


                // =============================================
                // 18. Commit Transaction
                //
                // No authentication response is returned
                // before successful commit.
                // =============================================

                cancellationToken.ThrowIfCancellationRequested();


                await transaction.CommitAsync(
                    CancellationToken.None
                );

                transactionCommitted = true;


                return successfulResult;
            }


            // =================================================
            // 19. Cancellation Management
            // =================================================

            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }


            // =================================================
            // 20. Optimistic Concurrency Management
            // =================================================

            catch (DbUpdateConcurrencyException)
            {
                _logger.LogWarning(
                    "Mobile OTP verification encountered " +
                    "a database concurrency conflict."
                );

                return MobileOtpVerificationResult.Failed(
                    MobileOtpVerificationStatus.ChallengeConflict
                );
            }


            // =================================================
            // 21. Database Update Failure
            // =================================================

            catch (DbUpdateException)
            {
                _logger.LogWarning(
                    "Mobile OTP verification encountered " +
                    "a database update failure."
                );

                return MobileOtpVerificationResult.Failed(
                    MobileOtpVerificationStatus.StorageFailure
                );
            }


            // =================================================
            // 22. Database Provider Failure
            // =================================================

            catch (DbException)
            {
                _logger.LogWarning(
                    "Mobile OTP verification encountered " +
                    "a database provider failure."
                );

                return MobileOtpVerificationResult.Failed(
                    MobileOtpVerificationStatus.StorageFailure
                );
            }


            // =================================================
            // 23. Unexpected Infrastructure Failure
            //
            // Do not log request data, raw exceptions,
            // OTP values or authentication tokens.
            // =================================================

            catch (Exception ex)
            {
                _logger.LogError(
                    "Mobile OTP verification failed. " +
                    "ExceptionType: {ExceptionType}",

                    ex.GetType().Name
                );

                return MobileOtpVerificationResult.Failed(
                    MobileOtpVerificationStatus.InternalError
                );
            }


            // =================================================
            // 24. Cleanup Database Tracking
            // =================================================

            finally
            {
                if (transactionStarted &&
                    !transactionCommitted)
                {
                    // Remove stale tracked state after a failed
                    // or uncommitted authentication operation.
                    //
                    // The service requires an isolated
                    // authentication unit of work.

                    _db.ChangeTracker.Clear();
                }
                else if (challenge != null)
                {
                    var entry = _db.Entry(challenge);

                    if (entry.State != EntityState.Detached)
                    {
                        entry.State = EntityState.Detached;
                    }
                }
            }
        }


        // =====================================================
        // 25. Register Failed OTP Attempt
        // =====================================================

        private static MobileOtpVerificationResult
            RegisterFailedAttempt(
                MobileOtpChallenge challenge,
                DateTime nowUtc)
        {
            if (challenge.FailedAttempts >=
                challenge.MaxAttempts)
            {
                return MobileOtpVerificationResult.Failed(
                    MobileOtpVerificationStatus
                        .ChallengeAttemptsExceeded
                );
            }


            // -------------------------------------------------
            // Increment FailedAttempts
            // -------------------------------------------------

            challenge.FailedAttempts++;


            var remainingAttempts = Math.Max(
                0,

                challenge.MaxAttempts -
                challenge.FailedAttempts
            );


            // -------------------------------------------------
            // Revoke Challenge when maximum attempts
            // have been reached.
            // -------------------------------------------------

            if (remainingAttempts == 0)
            {
                RevokeChallenge(
                    challenge,
                    nowUtc
                );


                return MobileOtpVerificationResult.Failed(
                    MobileOtpVerificationStatus
                        .ChallengeAttemptsExceeded,
                    0
                );
            }


            return MobileOtpVerificationResult.Failed(
                MobileOtpVerificationStatus.InvalidOtpCode,
                remainingAttempts
            );
        }


        // =====================================================
        // 26. Validate Challenge State
        // =====================================================

        private static MobileOtpVerificationStatus? ValidateChallengeState(
            MobileOtpChallenge challenge,
            DateTime nowUtc)
        {
            // =====================================================
            // 1. Previously Consumed Challenge
            // =====================================================

            if (challenge.ConsumedAtUtc.HasValue)
            {
                return MobileOtpVerificationStatus.ChallengeConsumed;
            }

            // =====================================================
            // 2. Revoked Challenge
            // =====================================================

            if (challenge.RevokedAtUtc.HasValue)
            {
                return MobileOtpVerificationStatus.ChallengeRevoked;
            }

            // =====================================================
            // 3. Invalid Creation Time
            // =====================================================

            if (challenge.CreatedAtUtc > nowUtc)
            {
                return MobileOtpVerificationStatus.ChallengeConflict;
            }

            // =====================================================
            // 4. Challenge Activation
            // =====================================================

            if (!challenge.ActivatedAtUtc.HasValue)
            {
                return MobileOtpVerificationStatus.ChallengeNotFound;
            }

            if (challenge.ActivatedAtUtc.Value < challenge.CreatedAtUtc ||
                challenge.ActivatedAtUtc.Value > nowUtc ||
                challenge.ActivatedAtUtc.Value >= challenge.ExpiresAtUtc)
            {
                return MobileOtpVerificationStatus.ChallengeConflict;
            }

            // =====================================================
            // 5. Challenge Expiration
            // =====================================================

            if (challenge.ExpiresAtUtc <= nowUtc)
            {
                return MobileOtpVerificationStatus.ChallengeExpired;
            }

            // =====================================================
            // 6. Maximum Verification Attempts
            // =====================================================

            if (challenge.MaxAttempts <= 0 ||
                challenge.FailedAttempts >= challenge.MaxAttempts)
            {
                return MobileOtpVerificationStatus.ChallengeAttemptsExceeded;
            }

            // =====================================================
            // Challenge Is Valid
            // =====================================================

            return null;
        }


        // =====================================================
        // 27. Revoke Challenge
        // =====================================================

        private static void RevokeChallenge(
            MobileOtpChallenge challenge,
            DateTime nowUtc)
        {
            if (challenge.ConsumedAtUtc.HasValue ||
                challenge.RevokedAtUtc.HasValue)
            {
                return;
            }


            challenge.RevokedAtUtc =
                nowUtc < challenge.CreatedAtUtc

                    ? DateTime.SpecifyKind(
                        challenge.CreatedAtUtc,
                        DateTimeKind.Utc
                    )

                    : nowUtc;
        }


        // =====================================================
        // 28. Map Account Security Result
        // =====================================================

        private static MobileOtpVerificationStatus MapSecurityStatus(
            MobileOtpChallengeStatus status)
        {
            return status switch
            {
                MobileOtpChallengeStatus.UserNotFound =>
                    MobileOtpVerificationStatus.UserNotFound,

                MobileOtpChallengeStatus.UserInactive =>
                    MobileOtpVerificationStatus.UserInactive,

                MobileOtpChallengeStatus.UserLockedOut =>
                    MobileOtpVerificationStatus.UserLockedOut,

                MobileOtpChallengeStatus.UserNotAllowed =>
                    MobileOtpVerificationStatus.UserNotAllowed,

                MobileOtpChallengeStatus.PhoneNumberNotConfirmed =>
                    MobileOtpVerificationStatus.PhoneNumberNotConfirmed,

                MobileOtpChallengeStatus.AmbiguousPhoneNumber =>
                    MobileOtpVerificationStatus.AmbiguousPhoneNumber,

                MobileOtpChallengeStatus.AdditionalAuthenticationRequired =>
                    MobileOtpVerificationStatus.AdditionalAuthenticationRequired,

                MobileOtpChallengeStatus.StorageFailure =>
                    MobileOtpVerificationStatus.StorageFailure,

                MobileOtpChallengeStatus.InternalError =>
                    MobileOtpVerificationStatus.InternalError,

                _ =>
                    MobileOtpVerificationStatus.AccountSecurityChanged
            };
        }


        // =====================================================
        // 29. Validate Verification Request
        // =====================================================

        private MobileOtpVerificationStatus? ValidateRequest(
            MobileOtpVerificationRequest request,
            out string normalizedPhoneNumber,
            out string normalizedRequestIp)
        {
            normalizedPhoneNumber = string.Empty;

            normalizedRequestIp = string.Empty;


            // -------------------------------------------------
            // Phone Number
            // -------------------------------------------------

            if (!_phoneNormalizer.TryNormalize(
                request.PhoneNumber,
                out normalizedPhoneNumber))
            {
                return MobileOtpVerificationStatus
                    .InvalidPhoneNumber;
            }


            // -------------------------------------------------
            // Challenge Identifier
            // -------------------------------------------------

            if (!_cryptographicService.IsValidChallengeId(
                request.ChallengeId))
            {
                return MobileOtpVerificationStatus
                    .InvalidChallengeId;
            }


            // -------------------------------------------------
            // OTP Code Format
            // -------------------------------------------------

            if (!_cryptographicService.IsValidCode(
                request.Code))
            {
                return MobileOtpVerificationStatus
                    .InvalidOtpCodeFormat;
            }


            // -------------------------------------------------
            // Device Identifier
            // -------------------------------------------------

            if (!IsValidDeviceId(
                request.DeviceId))
            {
                return MobileOtpVerificationStatus
                    .InvalidDeviceId;
            }


            // -------------------------------------------------
            // IP Address
            // -------------------------------------------------

            if (!TryNormalizeRequestIp(
                request.RequestIp,
                out normalizedRequestIp))
            {
                return MobileOtpVerificationStatus
                    .InvalidRequestIp;
            }


            // -------------------------------------------------
            // Optional Client Metadata
            // -------------------------------------------------

            if (!IsValidOptionalMetadata(
                    request.DeviceName,
                    MaxDeviceNameLength) ||

                !IsValidOptionalMetadata(
                    request.AppVersion,
                    MaxAppVersionLength) ||

                !IsValidOptionalMetadata(
                    request.UserAgent,
                    MaxUserAgentLength))
            {
                return MobileOtpVerificationStatus
                    .InvalidClientMetadata;
            }


            return null;
        }


        // =====================================================
        // 30. Validate Device Identifier
        // =====================================================

        private static bool IsValidDeviceId(
            string? deviceId)
        {
            if (string.IsNullOrWhiteSpace(deviceId) ||

                deviceId.Length > MaxDeviceIdLength)
            {
                return false;
            }


            foreach (var character in deviceId)
            {
                if (character < '\u0021' ||

                    character > '\u007E')
                {
                    return false;
                }
            }


            return true;
        }


        // =====================================================
        // 31. Validate Optional Client Metadata
        // =====================================================

        private static bool IsValidOptionalMetadata(
            string? value,
            int maxLength)
        {
            if (value == null)
            {
                return true;
            }

            if (value.Length > maxLength)
            {
                return false;
            }

            foreach (var character in value)
            {
                if (char.IsControl(character))
                {
                    return false;
                }
            }

            return true;
        }


        // =====================================================
        // 32. Normalize Request IP Address
        // =====================================================

        private static bool TryNormalizeRequestIp(
            string? requestIp,
            out string normalizedRequestIp)
        {
            normalizedRequestIp = string.Empty;


            if (string.IsNullOrWhiteSpace(requestIp) ||

                requestIp.Length > MaxRequestIpLength)
            {
                return false;
            }


            if (!IPAddress.TryParse(
                requestIp.Trim(),
                out var ipAddress))
            {
                return false;
            }


            // -------------------------------------------------
            // Normalize IPv4-Mapped IPv6
            // -------------------------------------------------

            if (ipAddress.IsIPv4MappedToIPv6)
            {
                ipAddress = ipAddress.MapToIPv4();
            }


            // -------------------------------------------------
            // Remove IPv6 Scope Identifier
            // -------------------------------------------------

            if (ipAddress.AddressFamily ==
                AddressFamily.InterNetworkV6)
            {
                ipAddress = new IPAddress(
                    ipAddress.GetAddressBytes()
                );
            }


            // -------------------------------------------------
            // Reject Unspecified IP Addresses
            // -------------------------------------------------

            if (ipAddress.Equals(IPAddress.Any) ||

                ipAddress.Equals(IPAddress.IPv6Any))
            {
                return false;
            }


            var canonicalIp =
                ipAddress.ToString();


            if (canonicalIp.Length >
                MaxRequestIpLength)
            {
                return false;
            }


            normalizedRequestIp = canonicalIp;

            return true;
        }


        // =====================================================
        // 33. Get Current UTC Time
        // =====================================================

        private DateTime GetUtcNow()
        {
            var nowUtc = _dateTimeService.UtcNow;


            if (nowUtc.Kind != DateTimeKind.Utc)
            {
                throw new InvalidOperationException(
                    "IDateTimeService must return UTC time."
                );
            }


            return nowUtc;
        }
    }
}