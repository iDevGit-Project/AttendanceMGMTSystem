using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.VModels.Students
{
    /// <summary>
    /// اطلاعات یک پرداخت متعلق به دوره مالی مشخص.
    /// </summary>
    public class StudentTuitionPaymentViewModel
    {
        public long Id { get; set; }

        public int StudentId { get; set; }

        public int StudentTuitionPeriodId { get; set; }

        // مبلغ پرداختی به تومان
        public decimal Amount { get; set; }

        // تاریخ واقعی ثبت پرداخت
        public DateTime PaidAt { get; set; }

        // توضیحات پرداخت
        public string? Note { get; set; }
    }
}
