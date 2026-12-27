namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// خطای اختصاصی سرویس احراز هویت موبایل.
    ///
    /// Attendance-Mobile v1.0
    /// API-04.2 - Password Authentication
    /// </summary>
    public sealed class MobileAuthenticationException : Exception
    {
        /// <summary>
        /// کد داخلی و استاندارد خطا.
        /// </summary>
        public AuthenticationErrorCode ErrorCode { get; }

        /// <summary>
        /// تعداد تلاش‌های باقی‌مانده، در صورت کاربرد.
        /// </summary>
        public int? RemainingAttempts { get; }

        /// <summary>
        /// مدت انتظار برای تلاش مجدد بر حسب ثانیه.
        /// </summary>
        public int? RetryAfterSeconds { get; }

        public MobileAuthenticationException(
            AuthenticationErrorCode errorCode,
            string message,
            int? remainingAttempts = null,
            int? retryAfterSeconds = null)
            : base(message)
        {
            ErrorCode = errorCode;
            RemainingAttempts = remainingAttempts;
            RetryAfterSeconds = retryAfterSeconds;
        }
    }
}
