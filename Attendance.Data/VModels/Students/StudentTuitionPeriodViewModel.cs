using Attendance.Data.Entities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.VModels.Students
{
    /// <summary>
    /// اطلاعات مالی یک دوره شش‌ماهه دانش‌آموز.
    /// </summary>
    public class StudentTuitionPeriodViewModel
    {
        public int Id { get; set; }

        public int StudentId { get; set; }

        // سال شمسی
        public int PersianYear { get; set; }

        // 1 = شش‌ماهه اول
        // 2 = شش‌ماهه دوم
        public byte HalfYear { get; set; }

        // عنوان دوره
        public string HalfYearTitle =>
            HalfYear == 1
                ? "شش‌ماهه اول"
                : HalfYear == 2
                    ? "شش‌ماهه دوم"
                    : "نامشخص";

        // عنوان کامل دوره
        public string PeriodTitle =>
            $"{HalfYearTitle} سال {PersianYear}";

        // شهریه مصوب دوره
        public decimal ApprovedAmount { get; set; }

        // تاریخ تصویب
        public DateTime ApprovedAt { get; set; }

        // مجموع پرداخت‌های همین دوره
        public decimal TotalPaid { get; set; }

        // مانده بدهی همین دوره
        public decimal RemainingAmount =>
            Math.Max(ApprovedAmount - TotalPaid, 0m);

        // وضعیت پرداخت همین دوره
        public PaymentStatus PaymentStatus
        {
            get
            {
                if (ApprovedAmount <= 0m || TotalPaid <= 0m)
                    return PaymentStatus.Unpaid;

                if (TotalPaid >= ApprovedAmount)
                    return PaymentStatus.Paid;

                return PaymentStatus.InProgress;
            }
        }

        // تعداد پرداخت‌های دوره
        public int PaymentCount => Payments.Count;

        // ریزپرداخت‌های همین دوره
        public List<StudentTuitionPaymentViewModel> Payments { get; set; }
            = new List<StudentTuitionPaymentViewModel>();
    }
}
