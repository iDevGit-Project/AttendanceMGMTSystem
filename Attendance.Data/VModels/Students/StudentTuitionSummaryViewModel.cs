using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.VModels.Students
{
    /// <summary>
    /// مجموعه اطلاعات مالی دوره‌ای یک دانش‌آموز.
    /// </summary>
    public class StudentTuitionSummaryViewModel
    {
        public int StudentId { get; set; }

        // تمام دوره‌های مالی دانش‌آموز
        public List<StudentTuitionPeriodViewModel> Periods { get; set; }
            = new List<StudentTuitionPeriodViewModel>();

        // آخرین دوره مصوب ثبت‌شده
        public StudentTuitionPeriodViewModel? LatestPeriod =>
            Periods
                .OrderByDescending(x => x.PersianYear)
                .ThenByDescending(x => x.HalfYear)
                .FirstOrDefault();

        // مجموع شهریه‌های مصوب تمام دوره‌ها
        public decimal TotalApproved =>
            Periods.Sum(x => x.ApprovedAmount);

        // مجموع پرداخت‌های تمام دوره‌ها
        public decimal TotalPaid =>
            Periods.Sum(x => x.TotalPaid);

        // مجموع مانده بدهی دوره‌ها
        // فقط برای گزارش تجمیعی؛ بدهی‌ها منتقل نمی‌شوند.
        public decimal TotalRemaining =>
            Periods.Sum(x => x.RemainingAmount);

        public int PeriodCount => Periods.Count;
    }
}
