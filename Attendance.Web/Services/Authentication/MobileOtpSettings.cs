using System.ComponentModel.DataAnnotations;

namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// تنظیمات امنیتی احراز هویت پیامکی اپلیکیشن موبایل.
    ///
    /// Attendance-Mobile v1.0
    /// API-04.3.2 - OTP Settings & Configuration
    /// </summary>
    public sealed class MobileOtpSettings
    {
        public const string SectionName = "MobileOtpSettings";

        // =====================================================
        // Cryptographic Configuration
        // =====================================================

        /// <summary>
        /// کلید محرمانه HMAC-SHA256 با کدگذاری Base64.
        /// مقدار کلید باید خارج از appsettings.json نگهداری شود.
        /// </summary>
        [Required]
        public string SecretKey { get; set; } = string.Empty;


        // =====================================================
        // OTP Configuration
        // =====================================================

        /// <summary>
        /// طول کد تأیید پیامکی.
        /// </summary>
        [Range(6, 6)]
        public int CodeLength { get; set; } = 6;

        /// <summary>
        /// مدت اعتبار OTP بر حسب ثانیه.
        /// </summary>
        [Range(60, 300)]
        public int ExpirationSeconds { get; set; } = 120;

        /// <summary>
        /// حداقل فاصله بین درخواست‌های ارسال مجدد.
        /// </summary>
        [Range(30, 300)]
        public int ResendIntervalSeconds { get; set; } = 60;

        /// <summary>
        /// حداکثر تلاش ناموفق برای هر Challenge.
        /// </summary>
        [Range(1, 5)]
        public int MaxVerificationAttempts { get; set; } = 5;


        // =====================================================
        // Request Rate Limiting
        // =====================================================

        /// <summary>
        /// بازه زمانی کنترل تعداد درخواست‌های OTP.
        /// </summary>
        [Range(5, 60)]
        public int RequestWindowMinutes { get; set; } = 15;

        /// <summary>
        /// حداکثر درخواست OTP برای هر شماره موبایل
        /// در بازه زمانی تعیین‌شده.
        /// </summary>
        [Range(1, 10)]
        public int MaxRequestsPerPhone { get; set; } = 5;

        /// <summary>
        /// حداکثر درخواست OTP از هر آدرس IP
        /// در بازه زمانی تعیین‌شده.
        /// </summary>
        [Range(1, 100)]
        public int MaxRequestsPerIp { get; set; } = 20;


        // =====================================================
        // Aggregate Verification Rate Limiting
        // =====================================================

        /// <summary>
        /// بازه زمانی کنترل تجمعی تلاش‌های اعتبارسنجی.
        /// </summary>
        [Range(5, 60)]
        public int VerificationWindowMinutes { get; set; } = 15;

        /// <summary>
        /// حداکثر تلاش ناموفق تجمعی برای هر شماره موبایل.
        /// </summary>
        [Range(1, 20)]
        public int MaxFailedVerificationsPerPhone { get; set; } = 10;

        /// <summary>
        /// حداکثر تلاش ناموفق تجمعی از هر آدرس IP.
        /// </summary>
        [Range(1, 100)]
        public int MaxFailedVerificationsPerIp { get; set; } = 30;


        // =====================================================
        // Data Retention
        // =====================================================

        /// <summary>
        /// مدت نگهداری Challengeهای منقضی یا خاتمه‌یافته.
        /// </summary>
        [Range(1, 30)]
        public int ChallengeRetentionDays { get; set; } = 7;
    }
}
