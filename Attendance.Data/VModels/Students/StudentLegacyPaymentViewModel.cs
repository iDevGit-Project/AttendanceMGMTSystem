using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.VModels.Students
{
    public class StudentLegacyPaymentViewModel
    {
        public long Id { get; set; }

        public int StudentId { get; set; }

        public decimal Amount { get; set; }

        public DateTime PaidAt { get; set; }

        public string? Note { get; set; }
    }
}
