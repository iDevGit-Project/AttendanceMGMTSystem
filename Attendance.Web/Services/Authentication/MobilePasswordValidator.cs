using Attendance.Data.Identity;
using Attendance.Web.Models.Api.Authentication;
using Microsoft.AspNetCore.Identity;

namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// اعتبارسنجی مستقل نام کاربری و رمز عبور
    /// برای اپلیکیشن موبایل.
    ///
    /// Attendance-Mobile v1.0
    /// API-04.2.2
    /// </summary>
    internal sealed class MobilePasswordValidator
    {
        private readonly UserManager<AppUser> _userManager;

        private readonly SignInManager<AppUser> _signInManager;

        private const string InvalidCredentialsMessage =
            "نام کاربری یا رمز عبور صحیح نیست.";

        private const string AuthenticationNotAllowedMessage =
            "امکان ورود به سامانه وجود ندارد.";

        public MobilePasswordValidator(
            UserManager<AppUser> userManager,
            SignInManager<AppUser> signInManager)
        {
            _userManager = userManager
                ?? throw new ArgumentNullException(
                    nameof(userManager));

            _signInManager = signInManager
                ?? throw new ArgumentNullException(
                    nameof(signInManager));
        }

        // =====================================================
        // Password Authentication
        // =====================================================

        public async Task<PasswordValidationResult> ValidateAsync(
            LoginRequestDto request,
            CancellationToken cancellationToken = default)
        {
            ArgumentNullException.ThrowIfNull(request);

            cancellationToken.ThrowIfCancellationRequested();

            // -------------------------------------------------
            // 1. Request Validation
            // -------------------------------------------------

            if (string.IsNullOrWhiteSpace(request.Username) ||
                string.IsNullOrEmpty(request.Password) ||
                request.Username.Length > 256 ||
                request.Password.Length > 1024 ||
                request.Device is null ||
                string.IsNullOrWhiteSpace(request.Device.DeviceId) ||
                request.Device.DeviceId.Length > 128 ||
                request.Device.DeviceName?.Length > 128 ||
                request.Device.AppVersion?.Length > 32)
            {
                throw new MobileAuthenticationException(
                    AuthenticationErrorCode.InvalidRequest,
                    "اطلاعات درخواست ورود معتبر نیست.");
            }

            // فقط نام کاربری Trim می‌شود.
            // رمز عبور نباید تغییر کند.

            var username = request.Username.Trim();

            // -------------------------------------------------
            // 2. Find Identity User
            // -------------------------------------------------

            var user = await _userManager.FindByNameAsync(username);

            cancellationToken.ThrowIfCancellationRequested();

            if (user is null)
            {
                throw new MobileAuthenticationException(
                    AuthenticationErrorCode.InvalidCredentials,
                    InvalidCredentialsMessage);
            }

            // -------------------------------------------------
            // 3. Account Status
            // -------------------------------------------------

            if (!user.IsActive)
            {
                throw new MobileAuthenticationException(
                    AuthenticationErrorCode.AccountDisabled,
                    AuthenticationNotAllowedMessage);
            }

            // -------------------------------------------------
            // 4. Lockout Validation
            // -------------------------------------------------

            if (await _userManager.IsLockedOutAsync(user))
            {
                throw new MobileAuthenticationException(
                    AuthenticationErrorCode.AccountLocked,
                    AuthenticationNotAllowedMessage);
            }

            cancellationToken.ThrowIfCancellationRequested();

            // -------------------------------------------------
            // 5. Password Validation
            // -------------------------------------------------
            //
            // CheckPasswordSignInAsync:
            // - اعتبارسنجی رمز عبور
            // - اعمال سیاست Lockout
            // - بررسی مجاز بودن ورود
            //
            // این متد Identity Cookie صادر نمی‌کند.
            // -------------------------------------------------

            var signInResult =
                await _signInManager.CheckPasswordSignInAsync(
                    user,
                    request.Password,
                    lockoutOnFailure: true);

            cancellationToken.ThrowIfCancellationRequested();

            // -------------------------------------------------
            // 6. Handle Authentication Result
            // -------------------------------------------------

            if (signInResult.IsLockedOut)
            {
                throw new MobileAuthenticationException(
                    AuthenticationErrorCode.AccountLocked,
                    AuthenticationNotAllowedMessage);
            }

            if (signInResult.IsNotAllowed)
            {
                throw new MobileAuthenticationException(
                    AuthenticationErrorCode.AuthenticationNotAllowed,
                    AuthenticationNotAllowedMessage);
            }

            if (!signInResult.Succeeded)
            {
                throw new MobileAuthenticationException(
                    AuthenticationErrorCode.InvalidCredentials,
                    InvalidCredentialsMessage);
            }

            // -------------------------------------------------
            // 7. Two-Factor Authentication Safety
            // -------------------------------------------------
            //
            // اگر برای حساب کاربر احراز هویت دومرحله‌ای
            // در Identity فعال شده باشد، نباید صرفاً
            // با اعتبارسنجی رمز عبور JWT صادر شود.
            // -------------------------------------------------

            if (await _userManager.GetTwoFactorEnabledAsync(user))
            {
                throw new MobileAuthenticationException(
                    AuthenticationErrorCode.AuthenticationNotAllowed,
                    AuthenticationNotAllowedMessage);
            }

            // -------------------------------------------------
            // 8. Role Authorization
            // -------------------------------------------------

            var roles = await _userManager.GetRolesAsync(user);

            cancellationToken.ThrowIfCancellationRequested();

            var hasAllowedRole = roles.Any(role =>
                string.Equals(
                    role,
                    "Developer",
                    StringComparison.OrdinalIgnoreCase)
                ||
                string.Equals(
                    role,
                    "Admin",
                    StringComparison.OrdinalIgnoreCase));

            if (!hasAllowedRole)
            {
                throw new MobileAuthenticationException(
                    AuthenticationErrorCode.AccessDenied,
                    AuthenticationNotAllowedMessage);
            }

            // -------------------------------------------------
            // 9. Return Validated Identity
            // -------------------------------------------------

            return new PasswordValidationResult(
                user,
                roles.ToArray());
        }
    }
}