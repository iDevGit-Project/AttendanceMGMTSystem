using Attendance.Data.Conext;
using Attendance.Web.Models.Api.Authentication;
using Attendance.Web.Services.Authentication.Models.Otp;

namespace Attendance.Web.Services.Authentication
{
    public sealed class RateLimitedMobileOtpVerificationService
        : IMobileOtpVerificationService
    {
        private readonly MobileOtpVerificationService _verificationService;

        private readonly IMobileOtpRateLimitService _rateLimiter;

        private readonly IMobilePhoneNormalizer _phoneNormalizer;

        public RateLimitedMobileOtpVerificationService(
            MobileOtpVerificationService verificationService,
            IMobileOtpRateLimitService rateLimiter,
            IMobilePhoneNormalizer phoneNormalizer)
        {
            _verificationService = verificationService;

            _rateLimiter = rateLimiter;

            _phoneNormalizer = phoneNormalizer;
        }

        // =====================================================
        // Rate-Limited OTP Verification
        // =====================================================

        public async Task<MobileOtpVerificationResult> VerifyAsync(
            MobileOtpVerificationRequest request,
            Func<
                ApplicationDbContext,
                MobileOtpVerifiedContext,
                CancellationToken,
                Task<AuthenticationResponseDto>> issueAuthenticationAsync,
            CancellationToken cancellationToken = default)
        {
            // =============================================
            // 1. Validate Request Phone Number
            // =============================================

            if (request is null ||
                !_phoneNormalizer.TryNormalize(
                    request.PhoneNumber,
                    out var normalizedPhone))
            {
                return MobileOtpVerificationResult.Failed(
                    MobileOtpVerificationStatus.InvalidPhoneNumber);
            }

            // =============================================
            // 2. Normalize Request IP
            // =============================================

            if (!MobileOtpClientInput.TryNormalizeIp(
                    request.RequestIp,
                    out var normalizedIp))
            {
                return MobileOtpVerificationResult.Failed(
                    MobileOtpVerificationStatus.InvalidRequestIp);
            }

            // =============================================
            // 3. Reserve Verification Attempt
            // =============================================

            var reservation =
                await _rateLimiter.ReserveAsync(
                    MobileOtpRateLimitKind.Verification,
                    normalizedPhone,
                    normalizedIp,
                    cancellationToken);

            if (!reservation.IsAllowed)
            {
                return MapRateLimitFailure(reservation);
            }

            // =============================================
            // 4. Execute Core Verification Service
            // =============================================

            var result =
                await _verificationService.VerifyAsync(
                    request,
                    issueAuthenticationAsync,
                    cancellationToken);

            // =============================================
            // 5. Mark Successful Authentication
            // =============================================

            if (result.IsSuccess)
            {
                await _rateLimiter
                    .MarkVerificationSucceededAsync(
                        reservation.EntryId,
                        CancellationToken.None);
            }

            // =============================================
            // 6. Return Verification Result
            // =============================================

            return result;
        }

        // =====================================================
        // Map Rate Limit Result
        // =====================================================

        private static MobileOtpVerificationResult MapRateLimitFailure(
            MobileOtpRateLimitResult result)
        {
            var status = result.Status switch
            {
                MobileOtpRateLimitStatus.PhoneLimitExceeded =>
                    MobileOtpVerificationStatus
                        .PhoneVerificationLimitExceeded,

                MobileOtpRateLimitStatus.IpLimitExceeded =>
                    MobileOtpVerificationStatus
                        .IpVerificationLimitExceeded,

                MobileOtpRateLimitStatus.StorageUnavailable =>
                    MobileOtpVerificationStatus.StorageFailure,

                _ => MobileOtpVerificationStatus.InternalError
            };

            return MobileOtpVerificationResult.Failed(status);
        }
    }
}