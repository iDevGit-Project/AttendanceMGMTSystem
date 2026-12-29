using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.Security
{
    /// <summary>
    /// Attendance-Mobile v1.0
    /// Mobile OTP Challenge Entity
    /// </summary>
    public class MobileOtpChallenge
    {
        // =====================================================
        // Primary Key
        // =====================================================

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long Id { get; set; }

        // =====================================================
        // Challenge Identity
        // =====================================================

        [Required]
        [MaxLength(43)]
        [Column(TypeName = "varchar(43)")]
        public string ChallengeId { get; set; } = string.Empty;

        // =====================================================
        // User Information
        // =====================================================

        [MaxLength(450)]
        public string? UserId { get; set; }

        // =====================================================
        // Phone and Device Information
        // =====================================================

        [Required]
        [MaxLength(64)]
        [Column(TypeName = "varchar(64)")]
        public string PhoneNumberHash { get; set; } = string.Empty;

        [Required]
        [MaxLength(128)]
        public string DeviceId { get; set; } = string.Empty;

        // =====================================================
        // OTP Verification Information
        // =====================================================

        [Required]
        [MaxLength(64)]
        [Column(TypeName = "varchar(64)")]
        public string CodeHash { get; set; } = string.Empty;

        // =====================================================
        // UTC Lifetime and Challenge State
        // =====================================================

        [Column(TypeName = "datetime2")]
        public DateTime CreatedAtUtc { get; set; }

        [Column(TypeName = "datetime2")]
        public DateTime ExpiresAtUtc { get; set; }

        // =====================================================
        // API-04.3.9 - Challenge Activation
        // =====================================================

        [Column(TypeName = "datetime2")]
        public DateTime? ActivatedAtUtc { get; set; }

        [Column(TypeName = "datetime2")]
        public DateTime? ConsumedAtUtc { get; set; }

        [Column(TypeName = "datetime2")]
        public DateTime? RevokedAtUtc { get; set; }

        // =====================================================
        // Verification Attempt Management
        // =====================================================

        public int FailedAttempts { get; set; } = 0;

        public int MaxAttempts { get; set; }

        // =====================================================
        // Network Information
        // =====================================================

        [Required]
        [MaxLength(64)]
        public string RequestIp { get; set; } = string.Empty;

        // =====================================================
        // Optimistic Concurrency
        // =====================================================

        [Timestamp]
        public byte[] RowVersion { get; set; }
            = Array.Empty<byte>();
    }
}
