using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.Security
{
    public class AuditEventsListVm
    {
        public IReadOnlyList<AuditEvent> Items { get; set; } = Array.Empty<AuditEvent>();

        public int Page { get; set; }
        public int PageSize { get; set; }
        public int Total { get; set; }

        public string? Q { get; set; } // search
        public string? UserName { get; set; }
        public string? Action { get; set; }
    }

}
