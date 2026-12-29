namespace Attendance.Web.Services.Authentication.Models.Otp
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.7.4 - OTP Security Policy Result
    ///
    /// Internal security result.
    /// Must never be exposed directly through a public API.
    /// </summary>
    public sealed class MobileOtpSecurityResult
    {
        // =====================================================
        // Constructor
        // =====================================================

        private MobileOtpSecurityResult(
            MobileOtpChallengeStatus status,
            string? userId)
        {
            Status = status;

            UserId = userId;
        }


        // =====================================================
        // Properties
        // =====================================================

        public MobileOtpChallengeStatus Status { get; }

        public string? UserId { get; }

        public bool IsSuccess =>
            Status == MobileOtpChallengeStatus.Success;


        // =====================================================
        // Successful Security Validation
        // =====================================================

        public static MobileOtpSecurityResult Succeeded(
            string userId)
        {
            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new ArgumentException(
                    "A valid user identifier is required.",
                    nameof(userId)
                );
            }

            if (userId.Length > 450)
            {
                throw new ArgumentException(
                    "The user identifier exceeds the allowed length.",
                    nameof(userId)
                );
            }

            return new MobileOtpSecurityResult(
                MobileOtpChallengeStatus.Success,
                userId
            );
        }


        // =====================================================
        // Failed Security Validation
        // =====================================================

        public static MobileOtpSecurityResult Failed(
            MobileOtpChallengeStatus status)
        {
            if (!Enum.IsDefined(
                typeof(MobileOtpChallengeStatus),
                status))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(status)
                );
            }

            if (status == MobileOtpChallengeStatus.Success ||
                status == MobileOtpChallengeStatus.Unknown)
            {
                throw new ArgumentException(
                    "An explicit failure status is required.",
                    nameof(status)
                );
            }

            return new MobileOtpSecurityResult(
                status,
                null
            );
        }
    }
}