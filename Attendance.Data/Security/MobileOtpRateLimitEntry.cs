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
    /// API-04.3.9 - Persistent OTP Rate Limiting
    /// </summary>
    public class MobileOtpRateLimitEntry
    {
        // =====================================================
        // Primary Key
        // =====================================================

        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public long Id { get; set; }

        // =====================================================
        // Operation Kind
        //
        // 1 = OTP Request
        // 2 = OTP Verification
        // =====================================================

        public byte Kind { get; set; }

        // =====================================================
        // Phone Number Hash
        // =====================================================

        [Required]
        [MaxLength(64)]
        [Column(TypeName = "varchar(64)")]
        public string PhoneNumberHash { get; set; } = string.Empty;

        // =====================================================
        // Client IP
        // =====================================================

        [Required]
        [MaxLength(64)]
        public string RequestIp { get; set; } = string.Empty;

        // =====================================================
        // Operation Time
        // =====================================================

        [Column(TypeName = "datetime2")]
        public DateTime CreatedAtUtc { get; set; }

        // =====================================================
        // Verification Result
        //
        // Pending or failed verification = false
        // Successfully committed authentication = true
        // =====================================================

        public bool Succeeded { get; set; } = false;
    }
}
