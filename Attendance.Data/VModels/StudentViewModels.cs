using Attendance.Data.Entities;
using Attendance.Data.VModels.Students;
using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.VModels
{
    // به دلیل عدم اربتاط با سیستم پرداخت کامل ویرایش گردید. StudentDeleteViewModel های اینجا به جز ViewModel با توجه به تغییراتی که در سیستم محاسبه شهریه دانش آموز داشتیم، کلیه 
    public class StudentListItemViewModel
    {
        public int Id { get; set; }
        public string? Photo { get; set; }

        public string FirstName { get; set; } = null!;
        public string LastName { get; set; } = null!;
        public string FullName => $"{FirstName} {LastName}";

        public string? EntryDateShamsi { get; set; }
        public string? BirthDateShamsi { get; set; }

        // نمایش وضعیت پرداخت (نمایشی)
        public PaymentStatus PaymentStatus { get; set; }

        public string PaymentStatusLabel =>
            PaymentStatus switch
            {
                PaymentStatus.Paid => "پرداخت شده",
                PaymentStatus.Unpaid => "پرداخت نشده",
                PaymentStatus.InProgress => "در حال پرداخت",
                _ => "-"
            };

        public string? FatherName { get; set; }
        public string? NationalCode { get; set; }
        public string? Grade { get; set; }
        public string? SchoolName { get; set; }
        public string? CoachName { get; set; }

        public bool IsActive { get; set; } = true;
        public string? InactiveReason { get; set; }

        public int? ClassId { get; set; }
        public string? ClassName { get; set; }

        public string? HomeAddress { get; set; }
        public OwnershipStatus OwnershipStatus { get; set; } = OwnershipStatus.Owner;

        public string? StudentPhone { get; set; }
        public string? FatherPhone { get; set; }
        public string? MotherPhone { get; set; }

        public bool IsParentInEitaa { get; set; }
        public string IsParentInEitaaLabel => IsParentInEitaa ? "عضو هستند" : "عضو نیستند";

        public string? FatherJob { get; set; }
        public string? MotherJob { get; set; }

        public decimal? LastAverageScore { get; set; }
        public string? LastAverageDescription { get; set; }

        public decimal? ApprovedSixMonthTuition { get; set; }

        // ✅ این باید از Sum(StudentPayments) پر شود (نمایشی)
        public decimal? PaidAmountSoFar { get; set; }

        // ====== ثبت فرم‌ها ======
        public string? WorkgroupName { get; set; }
        public Student.FormStatus ConsentForm { get; set; } = Student.FormStatus.Incomplete;
        public Student.FormStatus StudentInterviewForm { get; set; } = Student.FormStatus.Incomplete;
        public Student.FormStatus ParentInterviewForm { get; set; } = Student.FormStatus.Incomplete;
        public Student.FormStatus TalentTest { get; set; } = Student.FormStatus.Incomplete;
        public Student.FormStatus PsychologyForm { get; set; } = Student.FormStatus.Incomplete;
        public Student.FormStatus IQTest { get; set; } = Student.FormStatus.Incomplete;
        public Student.FormStatus WarkTest { get; set; } = Student.FormStatus.Incomplete;
    }

    public class StudentCreateViewModel
    {
        [Required(ErrorMessage = "فیلد نام الزامی است")]
        [StringLength(100)]
        [Display(Name = "نام")]
        public string FirstName { get; set; } = null!;

        [Required(ErrorMessage = "فیلد نام خانوادگی الزامی است")]
        [StringLength(100)]
        [Display(Name = "نام خانوادگی")]
        public string LastName { get; set; } = null!;

        // ====== تاریخ تولد ======
        [Display(Name = "سال تولد")]
        public int? BirthYear { get; set; }

        [Display(Name = "ماه تولد")]
        public int? BirthMonth { get; set; }

        [Display(Name = "روز تولد")]
        public int? BirthDay { get; set; }

        [Display(Name = "تاریخ تولد (شمسی)")]
        public string? BirthDateShamsi
        {
            get
            {
                if (BirthYear.HasValue && BirthMonth.HasValue && BirthDay.HasValue)
                    return $"{BirthYear:0000}/{BirthMonth:00}/{BirthDay:00}";
                return null;
            }
        }

        // ====== تاریخ ورود ======
        [Display(Name = "سال ورود")]
        public int? EntryYear { get; set; }

        [Display(Name = "ماه ورود")]
        public int? EntryMonth { get; set; }

        [Display(Name = "روز ورود")]
        public int? EntryDay { get; set; }

        [Display(Name = "تاریخ ورود (شمسی)")]
        public string? EntryDateShamsi
        {
            get
            {
                if (EntryYear.HasValue && EntryMonth.HasValue && EntryDay.HasValue)
                    return $"{EntryYear:0000}/{EntryMonth:00}/{EntryDay:00}";
                return null;
            }
        }

        [StringLength(100)]
        [Display(Name = "نام پدر")]
        public string? FatherName { get; set; }

        [StringLength(200)]
        [Display(Name = "نام مدرسه")]
        public string? SchoolName { get; set; }

        [StringLength(50)]
        [Display(Name = "پایه تحصیلی")]
        public string? Grade { get; set; }

        [StringLength(100)]
        [Display(Name = "نام مربی")]
        public string? CoachName { get; set; }

        [StringLength(10)]
        [Display(Name = "کد ملی")]
        public string? NationalCode { get; set; }

        [StringLength(200)]
        [Display(Name = "نام کارگروه")]
        public string? WorkgroupName { get; set; }

        // ========== ADDITIONAL FIELDS ==========
        [Display(Name = "آدرس منزل")]
        [StringLength(1000)]
        public string? HomeAddress { get; set; }

        [Display(Name = "وضعیت تملک")]
        public OwnershipStatus? OwnershipStatus { get; set; }

        [Display(Name = "شماره تماس دانش‌آموز")]
        [StringLength(15)]
        public string? StudentPhone { get; set; }

        [Display(Name = "شماره تماس پدر")]
        [StringLength(15)]
        public string? FatherPhone { get; set; }

        [Display(Name = "شماره تماس مادر")]
        [StringLength(15)]
        public string? MotherPhone { get; set; }

        [Display(Name = "عضویت والدین در کانال ایتا")]
        public bool IsParentInEitaa { get; set; }

        [Display(Name = "شغل پدر")]
        [StringLength(200)]
        public string? FatherJob { get; set; }

        [Display(Name = "شغل مادر")]
        [StringLength(200)]
        public string? MotherJob { get; set; }

        [Display(Name = "آخرین معدل (عددی)")]
        [Column(TypeName = "decimal(4,2)")]
        public decimal? LastAverageScore { get; set; }

        [Display(Name = "آخرین معدل (توضیح متنی)")]
        [StringLength(100)]
        public string? LastAverageDescription { get; set; }

        //// ===== Tuition =====
        //[Display(Name = "شهریه مصوب شش‌ماهه")]
        //[Column(TypeName = "decimal(18,0)")]
        //public decimal? ApprovedSixMonthTuition { get; set; }

        //// ✅ پرداخت اولیه (در صورت وارد کردن، تبدیل به StudentPayment می‌شود)
        //[Display(Name = "مبلغ پرداخت اولیه")]
        //[Column(TypeName = "decimal(18,0)")]
        //public decimal? InitialPaymentAmount { get; set; }

        // =========================================================
        // Tuition - Six-Month Period Architecture
        // =========================================================

        // سال شمسی مربوط به مصوبه شهریه
        [Display(Name = "سال شمسی شهریه")]
        [Range(1300, 1500, ErrorMessage = "سال شمسی شهریه معتبر نیست.")]
        public int? TuitionPersianYear { get; set; }

        // دوره شش‌ماهه
        // 1 = فروردین تا شهریور
        // 2 = مهر تا اسفند
        [Display(Name = "دوره شش‌ماهه شهریه")]
        [Range(1, 2, ErrorMessage = "دوره شش‌ماهه باید اول یا دوم باشد.")]
        public byte? TuitionHalfYear { get; set; }

        // مبلغ شهریه مصوب دوره انتخاب‌شده
        [Display(Name = "شهریه مصوب شش‌ماهه")]
        [Column(TypeName = "decimal(18,0)")]
        public decimal? ApprovedSixMonthTuition { get; set; }

        // مبلغ پرداخت اولیه برای همان دوره
        [Display(Name = "مبلغ پرداخت اولیه")]
        [Column(TypeName = "decimal(18,0)")]
        public decimal? InitialPaymentAmount { get; set; }

        // =========================================================
        // END Tuition
        // =========================================================

        // ===== فرم‌ها =====
        [Display(Name = "فرم تعهدنامه")]
        public Student.FormStatus ConsentForm { get; set; } = Student.FormStatus.Incomplete;

        [Display(Name = "فرم مصاحبه دانش‌آموز")]
        public Student.FormStatus StudentInterviewForm { get; set; } = Student.FormStatus.Incomplete;

        [Display(Name = "فرم مصاحبه والدین")]
        public Student.FormStatus ParentInterviewForm { get; set; } = Student.FormStatus.Incomplete;

        [Display(Name = "آزمون استعدادیابی")]
        public Student.FormStatus TalentTest { get; set; } = Student.FormStatus.Incomplete;

        [Display(Name = "فرم روانشناسی")]
        public Student.FormStatus PsychologyForm { get; set; } = Student.FormStatus.Incomplete;

        [Display(Name = "فرم آزمون هوش")]
        public Student.FormStatus IQTest { get; set; } = Student.FormStatus.Incomplete;

        [Display(Name = "فرم آزمون وارک")]
        public Student.FormStatus WarkTest { get; set; } = Student.FormStatus.Incomplete;

        [StringLength(1000)]
        [Display(Name = "علت غیرفعال‌سازی")]
        public string? InactiveReason { get; set; }

        [Display(Name = "کلاس")]
        public int? ClassId { get; set; }

        [Display(Name = "فعال/غیرفعال")]
        public bool IsActive { get; set; } = true;

        [Display(Name = "تصویر دانش‌آموز")]
        public IFormFile? Photo { get; set; }
    }

    public class StudentEditViewModel
    {
        [Required]
        public int Id { get; set; }

        [Required(ErrorMessage = "فیلد نام الزامی است")]
        [StringLength(100)]
        [Display(Name = "نام")]
        public string FirstName { get; set; } = null!;

        [Required(ErrorMessage = "فیلد نام خانوادگی الزامی است")]
        [StringLength(100)]
        [Display(Name = "نام خانوادگی")]
        public string LastName { get; set; } = null!;

        // ====== تاریخ تولد ======
        [Display(Name = "سال تولد")]
        public int? BirthYear { get; set; }

        [Display(Name = "ماه تولد")]
        public int? BirthMonth { get; set; }

        [Display(Name = "روز تولد")]
        public int? BirthDay { get; set; }

        [Display(Name = "تاریخ تولد (شمسی)")]
        public string? BirthDateShamsi { get; set; }

        // ====== تاریخ ورود ======
        [Display(Name = "سال ورود")]
        public int? EntryYear { get; set; }

        [Display(Name = "ماه ورود")]
        public int? EntryMonth { get; set; }

        [Display(Name = "روز ورود")]
        public int? EntryDay { get; set; }

        [Display(Name = "تاریخ ورود (شمسی)")]
        public string? EntryDateShamsi { get; set; }

        [StringLength(100)]
        [Display(Name = "نام پدر")]
        public string? FatherName { get; set; }

        [StringLength(200)]
        [Display(Name = "نام مدرسه")]
        public string? SchoolName { get; set; }

        [StringLength(300)]
        [Display(Name = "عکس فعلی")]
        public string? PhotoPath { get; set; }

        [StringLength(50)]
        [Display(Name = "پایه تحصیلی")]
        public string? Grade { get; set; }

        [StringLength(100)]
        [Display(Name = "نام مربی")]
        public string? CoachName { get; set; }

        [StringLength(10)]
        [Display(Name = "کد ملی")]
        public string? NationalCode { get; set; }

        [StringLength(1000)]
        [Display(Name = "علت غیرفعال‌سازی")]
        public string? InactiveReason { get; set; }

        [StringLength(200)]
        [Display(Name = "نام کارگروه")]
        public string? WorkgroupName { get; set; }

        // ========== ADDITIONAL FIELDS ==========
        [Display(Name = "آدرس منزل")]
        [StringLength(1000)]
        public string? HomeAddress { get; set; }

        [Display(Name = "وضعیت تملک")]
        public OwnershipStatus? OwnershipStatus { get; set; }

        [Display(Name = "شماره تماس دانش‌آموز")]
        [StringLength(15)]
        public string? StudentPhone { get; set; }

        [Display(Name = "شماره تماس پدر")]
        [StringLength(15)]
        public string? FatherPhone { get; set; }

        [Display(Name = "شماره تماس مادر")]
        [StringLength(15)]
        public string? MotherPhone { get; set; }

        [Display(Name = "عضویت والدین در کانال ایتا")]
        public bool IsParentInEitaa { get; set; }

        [Display(Name = "شغل پدر")]
        [StringLength(200)]
        public string? FatherJob { get; set; }

        [Display(Name = "شغل مادر")]
        [StringLength(200)]
        public string? MotherJob { get; set; }

        [Display(Name = "آخرین معدل (عددی)")]
        [Column(TypeName = "decimal(4,2)")]
        public decimal? LastAverageScore { get; set; }

        [Display(Name = "آخرین معدل (توضیح متنی)")]
        [StringLength(100)]
        public string? LastAverageDescription { get; set; }

        // ===== Tuition =====
        [Display(Name = "شهریه مصوب شش‌ماهه")]
        [Column(TypeName = "decimal(18,0)")]
        public decimal? ApprovedSixMonthTuition { get; set; }

        // ✅ فقط نمایش (از Sum(StudentPayments))
        [Display(Name = "مبلغ پرداخت‌شده تا کنون")]
        [Column(TypeName = "decimal(18,0)")]
        public decimal? PaidAmountSoFar { get; set; }

        // ✅ وضعیت پرداخت، فقط نمایش (در Controller محاسبه می‌شود)
        [Display(Name = "وضعیت پرداخت")]
        public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Unpaid;

        public string PaymentStatusLabel =>
            PaymentStatus switch
            {
                PaymentStatus.Paid => "پرداخت شده",
                PaymentStatus.Unpaid => "پرداخت نشده",
                PaymentStatus.InProgress => "در حال پرداخت",
                _ => "-"
            };

            public string PaymentStatusCssClass =>
        PaymentStatus switch
        {
            PaymentStatus.Paid => "mt-0 block w-full rounded border border-teal-100 px-3 py-2 text-center text-sm font-bold text-teal-700 bg-teal-100",
            PaymentStatus.InProgress => "mt-0 block w-full rounded border border-amber-100 px-3 py-2 text-center text-sm font-bold text-amber-700 bg-amber-100",
            PaymentStatus.Unpaid => "mt-0 block w-full rounded border border-rose-100 px-3 py-2 text-center text-sm font-bold text-rose-700 bg-rose-100",
            _ => "mt-0 block w-full rounded border border-slate-100 text-center text-sm font-bold text-slate-700 bg-slate-100"
        };

        public decimal RemainingAmount
        {
            get
            {
                var approved = ApprovedSixMonthTuition ?? 0;
                var paid = PaidAmountSoFar ?? 0;
                var remaining = approved - paid;
                return remaining < 0 ? 0 : remaining;
            }
        }

        // =========================================================
        // NEW: Tuition Period Management
        // =========================================================

        // شناسه دوره شهریه انتخاب‌شده
        [Display(Name = "دوره شهریه انتخاب‌شده")]
        public int? SelectedTuitionPeriodId { get; set; }

        // سال شمسی دوره
        [Display(Name = "سال شمسی شهریه")]
        [Range(1300, 1500, ErrorMessage = "سال شمسی معتبر نیست.")]
        public int? TuitionPersianYear { get; set; }

        // نیم‌سال انتخاب‌شده
        [Display(Name = "دوره شش‌ماهه")]
        [Range(1, 2, ErrorMessage = "دوره شش‌ماهه معتبر نیست.")]
        public byte? TuitionHalfYear { get; set; }

        // فهرست دوره‌های شهریه دانش‌آموز
        public List<StudentTuitionPeriodViewModel> TuitionPeriods { get; set; }
            = new();

        // پرداخت‌های قدیمی فاقد دوره شهریه
        public List<StudentLegacyPaymentViewModel> LegacyPayments { get; set; }
            = new List<StudentLegacyPaymentViewModel>();

        // آیا دوره انتخاب‌شده امکان دریافت پرداخت دارد؟
        public bool CanReceivePayment =>
            SelectedTuitionPeriodId.HasValue &&
            (ApprovedSixMonthTuition ?? 0m) > 0m &&
            RemainingAmount > 0m;

        // مبلغ پرداخت جدید
        [NotMapped]
        [Display(Name = "مبلغ پرداخت جدید")]
        public decimal? NewPaymentAmount { get; set; }

        // ===== فرم‌ها =====
        [Display(Name = "فرم تعهدنامه")]
        public Student.FormStatus ConsentForm { get; set; } = Student.FormStatus.Incomplete;

        [Display(Name = "فرم مصاحبه دانش‌آموز")]
        public Student.FormStatus StudentInterviewForm { get; set; } = Student.FormStatus.Incomplete;

        [Display(Name = "فرم مصاحبه والدین")]
        public Student.FormStatus ParentInterviewForm { get; set; } = Student.FormStatus.Incomplete;

        [Display(Name = "آزمون استعدادیابی")]
        public Student.FormStatus TalentTest { get; set; } = Student.FormStatus.Incomplete;

        [Display(Name = "فرم روانشناسی")]
        public Student.FormStatus PsychologyForm { get; set; } = Student.FormStatus.Incomplete;

        [Display(Name = "فرم آزمون هوش")]
        public Student.FormStatus IQTest { get; set; } = Student.FormStatus.Incomplete;

        [Display(Name = "فرم آزمون وارک")]
        public Student.FormStatus WarkTest { get; set; } = Student.FormStatus.Incomplete;

        [Display(Name = "کلاس")]
        public int? ClassId { get; set; }

        [Display(Name = "فعال/غیرفعال")]
        public bool IsActive { get; set; } = true;

        [Display(Name = "عکس جدید")]
        public IFormFile? Photo { get; set; }

        // RowVersion به صورت base64 برای ارسال در فرم
        public string? RowVersion { get; set; }
    }

    public class StudentDeleteViewModel
    {
        public int Id { get; set; }

        [Display(Name = "علت غیرفعال‌سازی")]
        [Required(ErrorMessage = "لطفاً دلیل غیرفعال‌سازی را وارد کنید.")]
        [StringLength(1000)]
        public string Reason { get; set; } = null!;
    }
}
