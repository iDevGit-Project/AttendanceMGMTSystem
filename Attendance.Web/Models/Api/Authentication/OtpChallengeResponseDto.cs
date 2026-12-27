namespace Attendance.Web.Models.Api.Authentication
{
    /// <summary>
    /// پاسخ درخواست ایجاد OTP Challenge.
    ///
    /// Attendance-Mobile v1.0
    /// API-04.1 - Authentication Contracts
    /// </summary>
    public sealed class OtpChallengeResponseDto
    {
        /// <summary>
        /// شناسه غیرقابل پیش‌بینی درخواست اعتبارسنجی OTP.
        /// </summary>
        public string ChallengeId { get; set; } = string.Empty;

        /// <summary>
        /// زمان انقضای درخواست بر مبنای UTC.
        /// </summary>
        public DateTime ExpiresAtUtc { get; set; }

        /// <summary>
        /// مدت اعتبار درخواست بر حسب ثانیه.
        /// </summary>
        public int ExpiresInSeconds { get; set; }

        /// <summary>
        /// مدت انتظار برای درخواست مجدد کد تأیید.
        /// </summary>
        public int ResendAfterSeconds { get; set; }

        /// <summary>
        /// پیام عمومی بدون افشای وضعیت حساب کاربری.
        /// </summary>
        public string Message { get; set; } =
            "اگر اطلاعات واردشده معتبر باشد، کد تأیید ارسال خواهد شد.";
    }
}