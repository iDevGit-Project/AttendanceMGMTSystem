namespace Attendance.Web.Services.Authentication.Models.Otp
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.7.2 - OTP Challenge Result
    ///
    /// نتیجه داخلی عملیات ایجاد OTP Challenge
    ///
    /// این مدل نباید مستقیماً توسط API
    /// برای کاربر Serialize شود.
    /// </summary>
    public sealed class MobileOtpChallengeResult
    {
        // =====================================================
        // Private Constructor
        //
        // جلوگیری از ایجاد نتیجه با وضعیت ناسازگار
        // =====================================================

        private MobileOtpChallengeResult(
            MobileOtpChallengeStatus status,
            string? challengeId,
            DateTime? expiresAtUtc,
            int expiresInSeconds,
            int retryAfterSeconds)
        {
            Status = status;

            ChallengeId = challengeId;

            ExpiresAtUtc = expiresAtUtc;

            ExpiresInSeconds = expiresInSeconds;

            RetryAfterSeconds = retryAfterSeconds;
        }


        // =====================================================
        // Internal Operation Status
        // =====================================================

        public MobileOtpChallengeStatus Status { get; }


        // =====================================================
        // Operation Success
        // =====================================================

        public bool IsSuccess =>
            Status == MobileOtpChallengeStatus.Success;


        // =====================================================
        // Public Challenge Identifier
        //
        // این مقدار حاوی رمز OTP نیست.
        // =====================================================

        public string? ChallengeId { get; }


        // =====================================================
        // Challenge Expiration Time - UTC
        // =====================================================

        public DateTime? ExpiresAtUtc { get; }


        // =====================================================
        // Remaining Challenge Lifetime
        // =====================================================

        public int ExpiresInSeconds { get; }


        // =====================================================
        // Retry Delay
        //
        // مدت انتظار پیشنهادی تا درخواست مجدد
        // =====================================================

        public int RetryAfterSeconds { get; }


        // =====================================================
        // 1. Create Successful Result
        // =====================================================

        public static MobileOtpChallengeResult Succeeded(
            string challengeId,
            DateTime expiresAtUtc,
            int expiresInSeconds,
            int retryAfterSeconds)
        {
            // -------------------------------------------------
            // Validate Challenge Identifier
            // -------------------------------------------------

            if (string.IsNullOrWhiteSpace(challengeId) ||
                challengeId.Length != 43)
            {
                throw new ArgumentException(
                    "The challenge identifier is invalid.",
                    nameof(challengeId)
                );
            }


            // -------------------------------------------------
            // Validate UTC Expiration
            // -------------------------------------------------

            if (expiresAtUtc.Kind != DateTimeKind.Utc)
            {
                throw new ArgumentException(
                    "The expiration time must be UTC.",
                    nameof(expiresAtUtc)
                );
            }


            // -------------------------------------------------
            // Validate Remaining Lifetime
            // -------------------------------------------------

            if (expiresInSeconds <= 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(expiresInSeconds),
                    "The challenge lifetime must be positive."
                );
            }


            // -------------------------------------------------
            // Validate Retry Delay
            // -------------------------------------------------

            if (retryAfterSeconds < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(retryAfterSeconds)
                );
            }


            // -------------------------------------------------
            // Create Successful Result
            // -------------------------------------------------

            return new MobileOtpChallengeResult(
                MobileOtpChallengeStatus.Success,
                challengeId,
                expiresAtUtc,
                expiresInSeconds,
                retryAfterSeconds
            );
        }


        // =====================================================
        // 2. Create Failed Result
        // =====================================================

        public static MobileOtpChallengeResult Failed(
            MobileOtpChallengeStatus status,
            int retryAfterSeconds = 0)
        {
            // -------------------------------------------------
            // Validate Failure Status
            // -------------------------------------------------

            if (!Enum.IsDefined(status) ||

                status == MobileOtpChallengeStatus.Success ||

                status == MobileOtpChallengeStatus.Unknown)
            {
                throw new ArgumentException(
                    "A valid failure status is required.",
                    nameof(status)
                );
            }


            // -------------------------------------------------
            // Validate Retry Delay
            // -------------------------------------------------

            if (retryAfterSeconds < 0)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(retryAfterSeconds)
                );
            }


            // -------------------------------------------------
            // Create Failed Result
            // -------------------------------------------------

            return new MobileOtpChallengeResult(
                status,
                null,
                null,
                0,
                retryAfterSeconds
            );
        }
    }
}
