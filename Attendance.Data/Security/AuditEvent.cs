using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.Security
{
    public class AuditEvent
    {
        [Key]
        public long Id { get; set; }

        public string? UserId { get; set; }

        [MaxLength(64)]
        public string? UserName { get; set; }

        [MaxLength(64)]
        public string? Role { get; set; }

        [MaxLength(64)]
        public string Category { get; set; } = "Action"; // Action / DataChange / ...

        [MaxLength(64)]
        public string Action { get; set; } = "";         // مثلا Students.Create

        [MaxLength(16)]
        public string Method { get; set; } = "GET";

        [MaxLength(256)]
        public string Path { get; set; } = "";

        [MaxLength(64)]
        public string Ip { get; set; } = "";

        [MaxLength(512)]
        public string UserAgent { get; set; } = "";

        public DateTime AtUtc { get; set; }

        [MaxLength(32)]
        public string AtShamsi { get; set; } = "";

        // اختیاری: داده تکمیلی
        [MaxLength(1024)]
        public string? Data { get; set; }
    }
}
