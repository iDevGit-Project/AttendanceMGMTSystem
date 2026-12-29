namespace Attendance.Web.Services.Authentication.Models.Otp
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.7.2 - OTP Challenge Request
    ///
    /// مدل داخلی درخواست ایجاد OTP Challenge
    ///
    /// این کلاس مستقیماً به عنوان مدل ورودی
    /// Controller یا API Endpoint استفاده نمی‌شود.
    /// </summary>
    public sealed class MobileOtpChallengeRequest
    {
        // =====================================================
        // Mobile Phone Number
        //
        // شماره موبایل ورودی کاربر
        // نرمال‌سازی توسط IMobilePhoneNormalizer
        // انجام خواهد شد.
        // =====================================================

        public string PhoneNumber { get; init; }
            = string.Empty;


        // =====================================================
        // Device Identifier
        //
        // شناسه اختصاصی نصب اپلیکیشن موبایل
        // حداکثر طول: 128 کاراکتر
        // =====================================================

        public string DeviceId { get; init; }
            = string.Empty;


        // =====================================================
        // Device Name
        //
        // نام یا مدل دستگاه موبایل
        // اختیاری
        // =====================================================

        public string? DeviceName { get; init; }


        // =====================================================
        // Application Version
        //
        // نسخه اپلیکیشن موبایل
        // اختیاری
        // =====================================================

        public string? AppVersion { get; init; }


        // =====================================================
        // Request IP Address
        //
        // این مقدار باید توسط سرور تعیین شود.
        // دریافت مستقیم از ورودی کاربر مجاز نیست.
        // =====================================================

        public string RequestIp { get; init; }
            = string.Empty;


        // =====================================================
        // User Agent
        //
        // اطلاعات درخواست HTTP
        // این مقدار توسط سرور استخراج می‌شود.
        // =====================================================

        public string? UserAgent { get; init; }
    }
}