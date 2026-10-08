using Attendance.Data.Entities.Attendance.Data.Entities;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.Entities
{
    /// <summary>
    /// مصوبه شهریه یک دانش‌آموز برای یک دوره شش‌ماهه مشخص.
    ///
    /// هر دانش‌آموز در هر سال شمسی حداکثر دو دوره دارد:
    /// HalfYear = 1 : شش‌ماهه اول
    /// HalfYear = 2 : شش‌ماهه دوم
    /// </summary>
    public class StudentTuitionPeriod
    {
        public int Id { get; set; }

        // =========================================================
        // Student
        // =========================================================

        [Required]
        public int StudentId { get; set; }

        public Student Student { get; set; } = default!;

        // =========================================================
        // Financial Period
        // =========================================================

        [Display(Name = "سال شمسی")]
        [Required]
        public int PersianYear { get; set; }

        /// <summary>
        /// 1 = شش‌ماهه اول
        /// 2 = شش‌ماهه دوم
        /// </summary>
        [Display(Name = "دوره شش‌ماهه")]
        [Required]
        public byte HalfYear { get; set; }

        // =========================================================
        // Approved Tuition
        // =========================================================

        [Display(Name = "شهریه مصوب دوره")]
        [Required]
        [Column(TypeName = "decimal(18,0)")]
        public decimal ApprovedAmount { get; set; }

        [Display(Name = "تاریخ تصویب شهریه")]
        [Required]
        public DateTime ApprovedAt { get; set; } = DateTime.Now;

        // =========================================================
        // Payments
        // =========================================================

        public ICollection<StudentPayment> Payments { get; set; }
            = new List<StudentPayment>();
    }
}