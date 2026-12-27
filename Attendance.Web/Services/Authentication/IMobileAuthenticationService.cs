using Attendance.Web.Models.Api.Authentication;
using System.Security.Claims;

namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// قرارداد اصلی سرویس احراز هویت اپلیکیشن موبایل.
    ///
    /// Attendance-Mobile v1.0
    /// API-04.1 - Authentication Contracts
    ///
    /// Responsibilities:
    /// - Password Authentication
    /// - OTP Authentication
    /// - Mobile Session Management
    /// - Refresh Token Rotation
    /// - Session Revocation
    /// - Authenticated User Information
    /// </summary>
    public interface IMobileAuthenticationService
    {
        // =====================================================
        // Password Authentication
        // =====================================================

        /// <summary>
        /// احراز هویت کاربر با نام کاربری و رمز عبور.
        /// </summary>
        Task<AuthenticationResponseDto> LoginAsync(
            LoginRequestDto request,
            CancellationToken cancellationToken = default);


        // =====================================================
        // OTP Challenge
        // =====================================================

        /// <summary>
        /// ایجاد درخواست اعتبارسنجی OTP و ارسال کد تأیید.
        /// </summary>
        Task<OtpChallengeResponseDto> RequestOtpAsync(
            OtpRequestDto request,
            CancellationToken cancellationToken = default);


        // =====================================================
        // OTP Verification
        // =====================================================

        /// <summary>
        /// اعتبارسنجی OTP و ایجاد نشست احرازشده موبایل.
        /// </summary>
        Task<AuthenticationResponseDto> VerifyOtpAsync(
            OtpVerifyRequestDto request,
            CancellationToken cancellationToken = default);


        // =====================================================
        // Refresh Token Rotation
        // =====================================================

        /// <summary>
        /// اعتبارسنجی Refresh Token و صدور مجموعه جدید توکن‌ها.
        /// </summary>
        Task<AuthenticationResponseDto> RefreshAsync(
            RefreshTokenRequestDto request,
            CancellationToken cancellationToken = default);


        // =====================================================
        // Session Revocation
        // =====================================================

        /// <summary>
        /// پایان نشست جاری و ابطال Refresh Tokenهای مرتبط.
        /// </summary>
        Task LogoutAsync(
            ClaimsPrincipal principal,
            LogoutRequestDto request,
            CancellationToken cancellationToken = default);


        // =====================================================
        // Current Authenticated User
        // =====================================================

        /// <summary>
        /// دریافت اطلاعات مجاز کاربر احرازشده.
        /// </summary>
        Task<AuthenticatedUserDto> GetCurrentUserAsync(
            ClaimsPrincipal principal,
            CancellationToken cancellationToken = default);
    }
}
