using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.Security
{
    /// <summary>
    /// مدل مدیریت نشست کاربران سامانه.
    ///
    /// Attendance-Mobile v1.0
    /// API-03.1 - Mobile Session Model
    ///
    /// Supports:
    /// - Web Sessions
    /// - Mobile Sessions
    /// </summary>
    public class UserSession
    {
        // =====================================================
        // Primary Key
        // =====================================================

        [Key]
        public long Id { get; set; }

        // =====================================================
        // User Information
        // =====================================================

        [Required]
        public string UserId { get; set; } = default!;

        [MaxLength(64)]
        public string UserName { get; set; } = string.Empty;

        [MaxLength(64)]
        public string? RoleAtLogin { get; set; }

        // =====================================================
        // Network Information
        // =====================================================

        [MaxLength(64)]
        public string Ip { get; set; } = string.Empty;

        [MaxLength(512)]
        public string UserAgent { get; set; } = string.Empty;

        [MaxLength(64)]
        public string? Os { get; set; }

        [MaxLength(64)]
        public string? Browser { get; set; }

        // =====================================================
        // Attendance-Mobile v1.0
        // Client and Device Information
        // =====================================================

        /// <summary>
        /// نوع Client ایجادکننده نشست.
        /// Supported values: Web, Mobile
        /// </summary>
        [Required]
        [MaxLength(16)]
        public string ClientType { get; set; } = "Web";

        /// <summary>
        /// شناسه اختصاصی نصب اپلیکیشن روی دستگاه.
        /// برای نشست‌های Web مقدار null خواهد بود.
        /// </summary>
        [MaxLength(128)]
        public string? DeviceId { get; set; }

        /// <summary>
        /// نام یا مدل دستگاه کاربر.
        /// </summary>
        [MaxLength(128)]
        public string? DeviceName { get; set; }

        /// <summary>
        /// نسخه اپلیکیشن موبایل.
        /// </summary>
        [MaxLength(32)]
        public string? AppVersion { get; set; }

        // =====================================================
        // Session DateTime Information
        // =====================================================

        public DateTime LoginAtUtc { get; set; }

        public DateTime? LogoutAtUtc { get; set; }

        [MaxLength(32)]
        public string? LoginAtShamsi { get; set; }

        [MaxLength(32)]
        public string? LogoutAtShamsi { get; set; }

        // =====================================================
        // Authentication Information
        // =====================================================

        public bool IsSuccessLogin { get; set; } = true;

        public bool IsOtpLogin { get; set; } = false;

        // =====================================================
        // Network Security Information
        // =====================================================

        public bool IsNetworkSuspected { get; set; } = false;

        [MaxLength(256)]
        public string? NetworkSuspectReason { get; set; }

        // =====================================================
        // Session Activity Information
        // =====================================================

        public DateTime? LastActivityAtUtc { get; set; }

        [MaxLength(32)]
        public string? LogoutReason { get; set; }

        // =====================================================
        // Attendance-Mobile v1.0
        // Refresh Token Navigation
        // =====================================================

        /// <summary>
        /// مجموعه Refresh Tokenهای مرتبط با نشست کاربر.
        /// </summary>
        public ICollection<UserRefreshToken> RefreshTokens { get; set; } = new List<UserRefreshToken>();
    }
}
