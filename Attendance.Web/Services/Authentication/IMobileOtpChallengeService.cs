using Attendance.Web.Services.Authentication.Models.Otp;

namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// API-04.3.7.2 - OTP Challenge Lifecycle Contract
    ///
    /// قرارداد سرویس مدیریت درخواست‌های OTP
    /// برای احراز هویت اپلیکیشن موبایل
    /// </summary>
    public interface IMobileOtpChallengeService
    {
        // =====================================================
        // 1. Request OTP Challenge
        //
        // Responsibilities:
        //
        // - Input Validation
        // - Phone Number Normalization
        // - User Security Validation
        // - Role Validation
        // - Request Rate Limiting
        // - Challenge Generation
        // - OTP Generation
        // - HMAC-SHA256 Hashing
        // - Previous Challenge Revocation
        // - Database Persistence
        // - SMS Delivery
        // - Safe Internal Result
        //
        // هیچ رمز خامی در نتیجه بازگردانده نمی‌شود.
        // =====================================================

        Task<MobileOtpChallengeResult> RequestChallengeAsync(
            MobileOtpChallengeRequest request,
            CancellationToken cancellationToken = default
        );


        // =====================================================
        // 2. Revoke OTP Challenge
        //
        // Internal Lifecycle Operation
        //
        // ابطال Challenge مصرف‌نشده و ابطال‌نشده
        //
        // این متد مستقیماً در اختیار API عمومی
        // قرار نخواهد گرفت.
        //
        // true:
        // Challenge successfully revoked.
        //
        // false:
        // Challenge not found or already finalized.
        // =====================================================

        Task<bool> RevokeChallengeAsync(
            string challengeId,
            CancellationToken cancellationToken = default
        );
    }
}
