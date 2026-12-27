using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.Security
{
    /// <summary>
    /// مدل ذخیره‌سازی امن Refresh Token کاربران موبایل.
    ///
    /// Attendance-Mobile v1.0
    /// API-03.2 - Refresh Token Entity
    ///
    /// Supports:
    /// - Token Rotation
    /// - Token Revocation
    /// - Token Reuse Detection
    /// - Optimistic Concurrency
    /// </summary>
    public class UserRefreshToken
    {
        // =====================================================
        // Primary Key
        // =====================================================

        [Key]
        public long Id { get; set; }

        // =====================================================
        // User Session Relationship
        // =====================================================

        /// <summary>
        /// شناسه نشست کاربر در جدول UserSessions.
        /// </summary>
        public long UserSessionId { get; set; }

        /// <summary>
        /// نشست مرتبط با Refresh Token.
        /// </summary>
        public UserSession UserSession { get; set; } = null!;

        // =====================================================
        // Token Security Information
        // =====================================================

        /// <summary>
        /// هش SHA-256 توکن با طول 64 کاراکتر Hexadecimal.
        /// مقدار اصلی Refresh Token نباید ذخیره شود.
        /// </summary>
        [Required]
        [MaxLength(64)]
        public string TokenHash { get; set; } = string.Empty;

        // =====================================================
        // Token Lifetime - UTC
        // =====================================================

        /// <summary>
        /// زمان ایجاد توکن بر مبنای UTC.
        /// </summary>
        public DateTime CreatedAtUtc { get; set; }

        /// <summary>
        /// زمان پایان اعتبار توکن بر مبنای UTC.
        /// </summary>
        public DateTime ExpiresAtUtc { get; set; }

        // =====================================================
        // Token Revocation
        // =====================================================

        /// <summary>
        /// زمان ابطال توکن.
        /// مقدار null به معنی عدم ابطال است.
        /// </summary>
        public DateTime? RevokedAtUtc { get; set; }

        /// <summary>
        /// علت ابطال Refresh Token.
        /// </summary>
        [MaxLength(64)]
        public string? RevocationReason { get; set; }

        // =====================================================
        // Token Rotation
        // =====================================================

        /// <summary>
        /// شناسه توکن جدیدی که جایگزین این توکن شده است.
        /// </summary>
        public long? ReplacedByTokenId { get; set; }

        /// <summary>
        /// توکن جایگزین در زنجیره Rotation.
        /// </summary>
        public UserRefreshToken? ReplacedByToken { get; set; }

        // =====================================================
        // Optimistic Concurrency
        // =====================================================

        /// <summary>
        /// کنترل هم‌زمانی عملیات تمدید و ابطال توکن.
        /// </summary>
        [Timestamp]
        public byte[] RowVersion { get; set; } = null!;
    }
}
