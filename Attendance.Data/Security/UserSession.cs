using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.Security
{
    public class UserSession
    {
        [Key]
        public long Id { get; set; }

        [Required]
        public string UserId { get; set; } = default!;

        [MaxLength(64)]
        public string UserName { get; set; } = "";

        [MaxLength(64)]
        public string? RoleAtLogin { get; set; }

        [MaxLength(64)]
        public string Ip { get; set; } = "";

        [MaxLength(512)]
        public string UserAgent { get; set; } = "";

        [MaxLength(64)]
        public string? Os { get; set; }

        [MaxLength(64)]
        public string? Browser { get; set; }

        public DateTime LoginAtUtc { get; set; }

        public DateTime? LogoutAtUtc { get; set; }

        [MaxLength(32)]
        public string? LoginAtShamsi { get; set; }

        [MaxLength(32)]
        public string? LogoutAtShamsi { get; set; }

        public bool IsSuccessLogin { get; set; } = true;

        // اگر کاربر با OTP وارد شده باشد
        public bool IsOtpLogin { get; set; } = false;

        // Flag مشکوک بودن شبکه (VPN/Proxy احتمالی)
        public bool IsNetworkSuspected { get; set; } = false;

        [MaxLength(256)]
        public string? NetworkSuspectReason { get; set; }

        // =====================================================
        // NEW: Session Timeout Management
        // =====================================================

        // آخرین فعالیت معتبر کاربر بر اساس UTC
        public DateTime? LastActivityAtUtc { get; set; }

        // علت خروج از سیستم
        [MaxLength(32)]
        public string? LogoutReason { get; set; }

        // =====================================================
        // END: Session Timeout Management
        // =====================================================
    }
}
