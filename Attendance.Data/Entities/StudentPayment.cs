using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.Entities
{
    namespace Attendance.Data.Entities
    {
        public class StudentPayment
        {
            public long Id { get; set; }

            [Required]
            public int StudentId { get; set; }

            public Student Student { get; set; } = default!;

            // =========================================================
            // NEW: Tuition Period
            // =========================================================

            // Nullable است تا پرداخت‌های قدیمی موجود در دیتابیس
            // بدون تغییر و بدون حذف باقی بمانند.
            //
            // پرداخت‌های جدید در معماری جدید باید به یک دوره
            // شش‌ماهه مشخص متصل شوند.
            public int? StudentTuitionPeriodId { get; set; }

            public StudentTuitionPeriod? StudentTuitionPeriod { get; set; }

            // =========================================================
            // END NEW: Tuition Period
            // =========================================================

            // مبلغ پرداختی (تومان)
            [Required]
            [Column(TypeName = "decimal(18,0)")]
            public decimal Amount { get; set; }

            // تاریخ ثبت پرداخت (به وقت سرور)
            [Required]
            public DateTime PaidAt { get; set; } = DateTime.Now;

            // توضیحات (اختیاری)
            [StringLength(500)]
            public string? Note { get; set; }

            // برای همزمانی/کنترل همزمان ثبت پرداخت‌ها
            [Timestamp]
            public byte[]? RowVersion { get; set; }
        }
    }
}
