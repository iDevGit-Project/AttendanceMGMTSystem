using Attendance.Web.Models.Api.Authentication;

namespace Attendance.Web.Services.Authentication.Models.Otp
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.8 - OTP Verification Result
    ///
    /// Internal verification result.
    /// Authentication response is exposed only
    /// after a successful database transaction commit.
    /// </summary>
    public sealed class MobileOtpVerificationResult
    {
        // =====================================================
        // Constructor
        // =====================================================

        private MobileOtpVerificationResult(
            MobileOtpVerificationStatus status,
            AuthenticationResponseDto? authentication,
            int remainingAttempts)
        {
            Status = status;

            Authentication = authentication;

            RemainingAttempts = remainingAttempts;
        }


        // =====================================================
        // Properties
        // =====================================================

        public MobileOtpVerificationStatus Status { get; }

        public bool IsSuccess =>
            Status == MobileOtpVerificationStatus.Success;

        public AuthenticationResponseDto? Authentication { get; }

        public int RemainingAttempts { get; }


        // =====================================================
        // Successful Verification
        // =====================================================

        public static MobileOtpVerificationResult Succeeded(
            AuthenticationResponseDto authentication)
        {
            ArgumentNullException.ThrowIfNull(authentication);

            if (authentication.SessionId <= 0 ||
                string.IsNullOrWhiteSpace(
                    authentication.AccessToken) ||
                string.IsNullOrWhiteSpace(
                    authentication.RefreshToken))
            {
                throw new ArgumentException(
                    "A complete authentication response is required.",
                    nameof(authentication)
                );
            }

            return new MobileOtpVerificationResult(
                MobileOtpVerificationStatus.Success,
                authentication,
                0
            );
        }


        // =====================================================
        // Failed Verification
        // =====================================================

        public static MobileOtpVerificationResult Failed(
            MobileOtpVerificationStatus status,
            int remainingAttempts = 0)
        {
            if (!Enum.IsDefined(status) ||

                status == MobileOtpVerificationStatus.Success ||

                status == MobileOtpVerificationStatus.Unknown)
            {
                throw new ArgumentException(
                    "A valid verification failure status is required.",
                    nameof(status)
                );
            }

            if (remainingAttempts < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(remainingAttempts)
                );
            }

            return new MobileOtpVerificationResult(
                status,
                null,
                remainingAttempts
            );
        }
    }
}