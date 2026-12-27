using Attendance.Data.Identity;

namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// قرارداد مرکزی تولید توکن‌های احراز هویت موبایل.
    /// Attendance-Mobile v1.0
    /// API-02.2
    /// </summary>
    public interface IJwtTokenService
    {
        /// <summary>
        /// تولید Access Token برای کاربر و نشست مشخص.
        /// </summary>
        AccessTokenResult GenerateAccessToken(
            AppUser user,
            IEnumerable<string> roles,
            long sessionId);

        /// <summary>
        /// تولید Refresh Token تصادفی و امن.
        /// </summary>
        RefreshTokenResult GenerateRefreshToken();

        /// <summary>
        /// محاسبه SHA-256 برای Refresh Token.
        /// </summary>
        string HashRefreshToken(string refreshToken);
    }

    /// <summary>
    /// نتیجه تولید Access Token.
    /// </summary>
    public sealed record AccessTokenResult(
        string Token,
        DateTime IssuedAtUtc,
        DateTime ExpiresAtUtc,
        int ExpiresInSeconds);

    /// <summary>
    /// نتیجه تولید Refresh Token.
    /// مقدار Token فقط برای تحویل به Client استفاده می‌شود.
    /// مقدار TokenHash برای ذخیره در دیتابیس استفاده می‌شود.
    /// </summary>
    public sealed record RefreshTokenResult(
        string Token,
        string TokenHash,
        DateTime CreatedAtUtc,
        DateTime ExpiresAtUtc);
}