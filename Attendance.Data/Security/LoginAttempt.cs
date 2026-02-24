using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.Security
{
    public class LoginAttempt
    {
        [Key]
        public long Id { get; set; }

        public string? UserId { get; set; }

        [MaxLength(64)]
        public string? UserName { get; set; }

        [MaxLength(64)]
        public string Type { get; set; } = "Password"; // Password / OTP

        [MaxLength(64)]
        public string Result { get; set; } = "Failed"; // Success / Failed / Locked / NotAllowed

        [MaxLength(64)]
        public string Ip { get; set; } = "";

        [MaxLength(512)]
        public string UserAgent { get; set; } = "";

        [MaxLength(64)]
        public string? Os { get; set; }

        [MaxLength(64)]
        public string? Browser { get; set; }

        public DateTime AtUtc { get; set; }

        [MaxLength(32)]
        public string AtShamsi { get; set; } = "";

        public int? RemainingAttempts { get; set; }

        public bool IsNetworkSuspected { get; set; } = false;

        [MaxLength(256)]
        public string? NetworkSuspectReason { get; set; }
    }

}
