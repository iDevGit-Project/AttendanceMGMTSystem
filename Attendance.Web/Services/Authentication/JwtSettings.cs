using System.ComponentModel.DataAnnotations;

namespace Attendance.Web.Services.Authentication
{
    /// <summary>
    /// تنظیمات مرکزی احراز هویت JWT نسخه موبایل سامانه.
    /// Attendance-Mobile v1.0
    /// </summary>
    public sealed class JwtSettings
    {
        public const string SectionName = "JwtSettings";

        [Required]
        public string Issuer { get; set; } = string.Empty;

        [Required]
        public string Audience { get; set; } = string.Empty;

        [Required]
        public string SecretKey { get; set; } = string.Empty;

        [Range(1, 60)]
        public int AccessTokenExpirationMinutes { get; set; } = 15;

        [Range(1, 30)]
        public int RefreshTokenExpirationDays { get; set; } = 7;

        [Range(0, 60)]
        public int ClockSkewSeconds { get; set; } = 30;
    }
}
