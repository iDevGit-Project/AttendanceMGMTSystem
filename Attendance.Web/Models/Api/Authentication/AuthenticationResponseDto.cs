namespace Attendance.Web.Models.Api.Authentication
{
    /// <summary>
    /// پاسخ موفق احراز هویت اپلیکیشن موبایل.
    /// Attendance-Mobile v1.0
    /// API-04.1
    /// </summary>
    public sealed class AuthenticationResponseDto
    {
        public long SessionId { get; set; }

        public string TokenType { get; set; } = "Bearer";

        public string AccessToken { get; set; } = string.Empty;

        public string RefreshToken { get; set; } = string.Empty;

        public int ExpiresInSeconds { get; set; }

        public DateTime AccessTokenExpiresAtUtc { get; set; }

        public DateTime RefreshTokenExpiresAtUtc { get; set; }

        public AuthenticatedUserDto User { get; set; } = null!;
    }
}
