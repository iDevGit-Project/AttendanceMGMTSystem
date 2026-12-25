using Attendance.Data.Conext;
using Attendance.Data.Entities;
using Attendance.Data.VModels;
using Attendance.Data.VModels.Students;
using Attendance.Web.Helpers;
using Attendance.Web.Hubs;
using Attendance.Web.Services;
using Attendance.Web.Services.DateTimes;
using Attendance.Web.Tools;
using Azure.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;
using System.Globalization;
using System.Text.Json;

namespace Attendance.Web.Controllers
{
    public class StudentsController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<StudentsController> _logger;
        private readonly IHubContext<StudentsHub> _hub; // StudentsHub: نام Hub شما
        private readonly IDateTimeService _dateTimeService;

        public StudentsController(
            ApplicationDbContext db,
            IWebHostEnvironment env,
            ILogger<StudentsController> logger,
            IHubContext<StudentsHub> hub,
            IDateTimeService dateTimeService)
        {
            _db = db;
            _env = env;
            _logger = logger;
            _hub = hub;
            _dateTimeService = dateTimeService
                ?? throw new ArgumentNullException(nameof(dateTimeService));
        }

        public async Task<IActionResult> Index(int page = 1, int pageSize = 5, string? search = null)
        {
            if (page < 1) page = 1;
            var allowedPageSizes = new[] { 5, 10, 25, 50 };
            if (!allowedPageSizes.Contains(pageSize)) pageSize = 5;

            // ===== Query پایه =====
            //var query = _db.Students
            //    .AsNoTracking()
            //    .AsQueryable();
            var query = _db.Students
                .AsNoTracking()
                .Where(s => s.IsActive)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var q = search.Trim();
                query = query.Where(s =>
                    s.FirstName.Contains(q) ||
                    s.LastName.Contains(q) ||
                    (s.NationalCode ?? "").Contains(q)
                );
            }

            // ===== آمار کل سیستم (IgnoreQueryFilters) =====
            var totalStudents = await _db.Students.IgnoreQueryFilters().CountAsync();
            var inactiveStudents = await _db.Students.IgnoreQueryFilters().CountAsync(s => !s.IsActive);

            // ===== تعداد آیتم‌های همین لیست (با search) =====
            var totalCountForList = await query.CountAsync();

            var totalPages = (int)Math.Ceiling(totalCountForList / (double)pageSize);
            if (totalPages == 0) totalPages = 1;
            if (page > totalPages) page = totalPages;

            // ===== صفحه فعلی: فقط فیلدهای لازم =====
            var pageItems = await query
                .OrderBy(s => s.LastName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(s => new
                {
                    s.Id,
                    s.PhotoPath,
                    s.FirstName,
                    s.LastName,
                    s.NationalCode,
                    s.Grade,
                    s.SchoolName,
                    s.CoachName,
                    s.IsActive,
                    s.InactiveReason,
                    s.EntryDate,
                    s.BirthDate,
                    s.WorkgroupName,
                    s.ConsentForm,
                    s.StudentInterviewForm,
                    s.ParentInterviewForm,
                    s.TalentTest,
                    s.PsychologyForm,
                    s.IQTest,
                    s.WarkTest,

                    s.HomeAddress,
                    s.StudentPhone,
                    s.FatherPhone,
                    s.MotherPhone,
                    s.IsParentInEitaa,
                    s.FatherJob,
                    s.MotherJob,
                    s.OwnershipStatus,
                    s.LastAverageScore,
                    s.LastAverageDescription,

                    s.ApprovedSixMonthTuition,

                    // اگر Navigation Class دارید:
                    ClassName = s.Class != null ? s.Class.Name : "",
                    s.ClassId,
                })
                .ToListAsync();

            // ===== فقط StudentId های همین صفحه =====
            var ids = pageItems.Select(x => x.Id).ToList();

            // ===== Aggregate پرداخت‌ها برای همین صفحه (یک Query) =====
            var paidMap = await _db.StudentPayments
                .AsNoTracking()
                .Where(p => ids.Contains(p.StudentId))
                .GroupBy(p => p.StudentId)
                .Select(g => new
                {
                    StudentId = g.Key,
                    PaidSum = g.Sum(x => (decimal?)x.Amount) ?? 0m
                })
                .ToDictionaryAsync(x => x.StudentId, x => x.PaidSum);

            // ===== ساخت VM + محاسبه وضعیت پرداخت در حافظه =====
            var students = pageItems.Select(s =>
            {
                var approved = s.ApprovedSixMonthTuition ?? 0m;
                paidMap.TryGetValue(s.Id, out var paidSum);

                // clamp برای نمایش
                var clampedPaid = (approved > 0 && paidSum > approved) ? approved : paidSum;
                decimal? paidSoFarNullable = clampedPaid > 0 ? clampedPaid : null;

                PaymentStatus status;
                if (approved <= 0)
                    status = PaymentStatus.Unpaid;
                else if (clampedPaid <= 0)
                    status = PaymentStatus.Unpaid;
                else if (clampedPaid >= approved)
                    status = PaymentStatus.Paid;
                else
                    status = PaymentStatus.InProgress;

                return new StudentListItemViewModel
                {
                    Id = s.Id,
                    Photo = s.PhotoPath ?? "/uploads/students/default.png",
                    FirstName = s.FirstName,
                    LastName = s.LastName,
                    NationalCode = s.NationalCode,
                    Grade = s.Grade,
                    SchoolName = s.SchoolName,
                    CoachName = s.CoachName,
                    IsActive = s.IsActive,
                    InactiveReason = s.InactiveReason,
                    ClassId = s.ClassId,
                    ClassName = s.ClassName,

                    EntryDateShamsi = _dateTimeService.ToPersianDate(s.EntryDate),
                    BirthDateShamsi = _dateTimeService.ToPersianDate(s.BirthDate),
                    WorkgroupName = s.WorkgroupName,

                    ConsentForm = s.ConsentForm,
                    StudentInterviewForm = s.StudentInterviewForm,
                    ParentInterviewForm = s.ParentInterviewForm,
                    TalentTest = s.TalentTest,
                    PsychologyForm = s.PsychologyForm,
                    IQTest = s.IQTest,
                    WarkTest = s.WarkTest,

                    HomeAddress = s.HomeAddress,
                    StudentPhone = s.StudentPhone,
                    FatherPhone = s.FatherPhone,
                    MotherPhone = s.MotherPhone,
                    IsParentInEitaa = s.IsParentInEitaa,
                    FatherJob = s.FatherJob,
                    MotherJob = s.MotherJob,
                    OwnershipStatus = s.OwnershipStatus,
                    LastAverageScore = s.LastAverageScore,
                    LastAverageDescription = s.LastAverageDescription,

                    // ✅ منبع حقیقت: StudentPayments
                    ApprovedSixMonthTuition = s.ApprovedSixMonthTuition,
                    PaidAmountSoFar = paidSoFarNullable,
                    PaymentStatus = status
                };
            }).ToList();

            var vm = new StudentsIndexViewModel
            {
                Students = students,
                TotalStudents = totalStudents,
                InactiveStudents = inactiveStudents,
                Page = page,
                PageSize = pageSize,
                TotalPages = totalPages,
                Search = search
            };

            if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
                return PartialView("Index", vm);

            return View(vm);
        }

        [HttpGet]
        public async Task<IActionResult> ListPaged(int page = 1, int pageSize = 5)
        {
            //var totalCount = await _db.Students.CountAsync();
            //var inactiveCount = await _db.Students.CountAsync(s => !s.IsActive);
            var totalCount = await _db.Students
                .IgnoreQueryFilters()
                .CountAsync();

            var inactiveCount = await _db.Students
                .IgnoreQueryFilters()
                .CountAsync(s => !s.IsActive);

            var activeCount = totalCount - inactiveCount;
            //var entities = await _db.Students
            //    .Include(s => s.Class)
            //    .OrderBy(s => s.LastName)
            //    .Skip((page - 1) * pageSize)
            //    .Take(pageSize)
            //    .AsNoTracking()
            //    .ToListAsync();
            var entities = await _db.Students
                .Where(s => s.IsActive)
                .Include(s => s.Class)
                .OrderBy(s => s.LastName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .AsNoTracking()
                .ToListAsync();

            var students = entities.Select(s => new StudentListItemViewModel
            {
                Id = s.Id,
                Photo = s.PhotoPath ?? "/uploads/students/default.png",
                FirstName = s.FirstName,
                LastName = s.LastName,
                NationalCode = s.NationalCode,
                Grade = s.Grade,
                SchoolName = s.SchoolName,
                CoachName = s.CoachName,
                IsActive = s.IsActive,
                InactiveReason = s.InactiveReason,
                ClassId = s.ClassId,
                ClassName = s.Class != null ? s.Class.Name : "",
                PaymentStatus = s.PaymentStatus,
                EntryDateShamsi = _dateTimeService.ToPersianDate(s.EntryDate),
                BirthDateShamsi = _dateTimeService.ToPersianDate(s.BirthDate)
            }).ToList();

            return Json(new
            {
                total = totalCount,
                inactive = inactiveCount,
                students
            });
        }

        public async Task<IActionResult> Archive()
        {
            var entities = await _db.Students
                            .IgnoreQueryFilters()
                            .Where(s => !s.IsActive)
                            .AsNoTracking()
                            .Include(s => s.Class)
                            .OrderByDescending(s => s.DeletedAt)
                            .ToListAsync();

            var students = entities.Select(s => new StudentListItemViewModel
            {
                Id = s.Id,
                Photo = s.PhotoPath ?? "/uploads/students/default.png",
                FirstName = s.FirstName,
                LastName = s.LastName,
                NationalCode = s.NationalCode,
                Grade = s.Grade,
                SchoolName = s.SchoolName,
                CoachName = s.CoachName,
                IsActive = s.IsActive,
                InactiveReason = s.InactiveReason,
                ClassId = s.ClassId,
                ClassName = s.Class != null ? s.Class.Name : "",
                PaymentStatus = s.PaymentStatus,
                EntryDateShamsi = _dateTimeService.ToPersianDate(s.EntryDate),
                BirthDateShamsi = _dateTimeService.ToPersianDate(s.BirthDate)
            }).ToList();

            return View("Archive", students);
        }

        public async Task<IActionResult> Details(int id)
        {
            // =========================================================
            // 1. دریافت اطلاعات دانش‌آموز
            // شامل دانش‌آموزان فعال و غیرفعال
            // =========================================================

            var s = await _db.Students
                .IgnoreQueryFilters()
                .Include(x => x.Class)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id);

            if (s == null)
                return NotFound();

            // =========================================================
            // 2. دریافت تمام دوره‌های شهریه دانش‌آموز
            // =========================================================

            var tuitionPeriods = await _db.StudentTuitionPeriods
                .AsNoTracking()
                .Where(x => x.StudentId == s.Id)
                .OrderByDescending(x => x.PersianYear)
                .ThenByDescending(x => x.HalfYear)
                .ToListAsync();

            // =========================================================
            // 3. دریافت پرداخت‌های متعلق به دوره‌های دانش‌آموز
            // =========================================================

            var periodIds = tuitionPeriods
                .Select(x => x.Id)
                .ToList();

            var periodPayments = await _db.StudentPayments
                .AsNoTracking()
                .Where(x =>
                    x.StudentId == s.Id &&
                    x.StudentTuitionPeriodId.HasValue &&
                    periodIds.Contains(x.StudentTuitionPeriodId.Value))
                .OrderByDescending(x => x.PaidAt)
                .ThenByDescending(x => x.Id)
                .ToListAsync();

            // =========================================================
            // 4. ایجاد ViewModel مربوط به هر دوره مالی
            // =========================================================

            var periodViewModels = tuitionPeriods
                .Select(period =>
                {
                    var paymentsOfPeriod = periodPayments
                        .Where(p => p.StudentTuitionPeriodId == period.Id)
                        .Select(p => new StudentTuitionPaymentViewModel
                        {
                            Id = p.Id,
                            StudentId = p.StudentId,
                            StudentTuitionPeriodId = period.Id,
                            Amount = p.Amount,
                            PaidAt = p.PaidAt,
                            Note = p.Note
                        })
                        .ToList();

                    return new StudentTuitionPeriodViewModel
                    {
                        Id = period.Id,
                        StudentId = period.StudentId,
                        PersianYear = period.PersianYear,
                        HalfYear = period.HalfYear,
                        ApprovedAmount = period.ApprovedAmount,
                        ApprovedAt = period.ApprovedAt,

                        TotalPaid = paymentsOfPeriod.Sum(p => p.Amount),

                        Payments = paymentsOfPeriod
                    };
                })
                .ToList();

            // =========================================================
            // 5. ایجاد خلاصه مالی تمام دوره‌های دانش‌آموز
            // =========================================================

            var tuitionSummary = new StudentTuitionSummaryViewModel
            {
                StudentId = s.Id,
                Periods = periodViewModels
            };

            // =========================================================
            // 6. آخرین دوره مصوب دانش‌آموز
            //
            // توجه:
            // آخرین دوره مصوب لزوماً دوره جاری تقویمی نیست.
            // =========================================================

            var latestPeriod = tuitionSummary.LatestPeriod;

            decimal approved = latestPeriod?.ApprovedAmount ?? 0m;
            decimal paidSum = latestPeriod?.TotalPaid ?? 0m;
            decimal remaining = latestPeriod?.RemainingAmount ?? 0m;

            PaymentStatus finalStatus =
                latestPeriod?.PaymentStatus ?? PaymentStatus.Unpaid;

            decimal? finalPaidAmountSoFar =
                paidSum > 0m ? paidSum : null;

            // =========================================================
            // 7. آماده‌سازی اطلاعات مالی برای Details.cshtml
            // =========================================================

            ViewBag.TuitionSummary = tuitionSummary;

            ViewBag.LatestTuitionPeriod = latestPeriod;

            ViewBag.RemainingAmount = remaining;

            // حفظ سازگاری با جدول ریزپرداخت‌های فعلی Details
            // فقط پرداخت‌های آخرین دوره مصوب نمایش داده می‌شوند.
            //
            // در مرحله اصلاح View، نمایش تمام دوره‌ها
            // و ریزپرداخت‌های مستقل هر دوره اضافه خواهد شد.

            ViewBag.Payments = latestPeriod?.Payments;

            // =========================================================
            // 8. ساخت ViewModel اصلی دانش‌آموز
            // تمام اطلاعات غیرمالی مطابق اکشن قبلی حفظ شده‌اند.
            // =========================================================

            var vm = new StudentListItemViewModel
            {
                Id = s.Id,

                Photo = string.IsNullOrWhiteSpace(s.PhotoPath)
                    ? "/uploads/students/default.png"
                    : s.PhotoPath,

                FirstName = s.FirstName,
                LastName = s.LastName,
                NationalCode = s.NationalCode,
                Grade = s.Grade,
                SchoolName = s.SchoolName,
                CoachName = s.CoachName,

                IsActive = s.IsActive,
                InactiveReason = s.InactiveReason,
                IsParentInEitaa = s.IsParentInEitaa,

                ClassId = s.ClassId,
                ClassName = s.Class?.Name,

                ConsentForm = s.ConsentForm,
                StudentInterviewForm = s.StudentInterviewForm,
                ParentInterviewForm = s.ParentInterviewForm,
                TalentTest = s.TalentTest,
                PsychologyForm = s.PsychologyForm,
                IQTest = s.IQTest,
                WarkTest = s.WarkTest,

                StudentPhone = s.StudentPhone,
                FatherPhone = s.FatherPhone,
                MotherPhone = s.MotherPhone,

                FatherJob = s.FatherJob,
                MotherJob = s.MotherJob,

                HomeAddress = s.HomeAddress,

                OwnershipStatus = s.OwnershipStatus,

                LastAverageScore = s.LastAverageScore,
                LastAverageDescription = s.LastAverageDescription,

                // =====================================================
                // اطلاعات مالی آخرین دوره مصوب
                // =====================================================

                ApprovedSixMonthTuition =
                    latestPeriod != null ? approved : null,

                PaidAmountSoFar = finalPaidAmountSoFar,

                PaymentStatus = finalStatus,

                // =====================================================
                // تاریخ‌های شمسی
                // =====================================================

                EntryDateShamsi =
                    _dateTimeService.ToPersianDate(s.EntryDate),

                BirthDateShamsi =
                    _dateTimeService.ToPersianDate(s.BirthDate)
            };

            return View(vm);
        }

        [HttpGet]
        public IActionResult Create()
        {
            // =========================================================
            // NEW: تعیین سال شمسی و نیم‌سال جاری
            // =========================================================

            var persianCalendar = new System.Globalization.PersianCalendar();
            var today = _dateTimeService.IranToday;

            var currentPersianYear = persianCalendar.GetYear(today);
            var currentPersianMonth = persianCalendar.GetMonth(today);

            byte currentHalfYear = (byte)(currentPersianMonth <= 6 ? 1 : 2);

            var vm = new Data.VModels.StudentCreateViewModel
            {
                TuitionPersianYear = currentPersianYear,
                TuitionHalfYear = currentHalfYear
            };

            // در صورت نیاز select lists را اینجا لود کن (مثال):
            // ViewBag.Classes = new SelectList(_db.Classes.AsNoTracking().ToList(), "Id", "Name");

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Data.VModels.StudentCreateViewModel model, IFormFile? Photo)
        {
            // =========================================================
            // Helper: Collect ModelState Errors
            // =========================================================

            string CollectModelErrors()
            {
                var errors = ModelState
                    .Where(kvp => kvp.Value?.Errors?.Count > 0)
                    .SelectMany(kvp => kvp.Value!.Errors.Select(e =>
                        $"{kvp.Key}: {e.ErrorMessage}"))
                    .ToList();

                return errors.Count == 0 ? "" : string.Join(" | ", errors);
            }

            // =========================================================
            // 1) Validate Model
            // =========================================================

            if (!ModelState.IsValid)
            {
                var details = CollectModelErrors();

                TempData["NotifyJson"] = JsonSerializer.Serialize(new
                {
                    type = "error",
                    message = string.IsNullOrWhiteSpace(details)
                        ? "اطلاعات وارد شده معتبر نیست. لطفاً کلیه مقادیر را بررسی کنید."
                        : $"فرم نامعتبر است: {details}"
                });

                ViewBag.Classes = new SelectList(
                    await _db.Classes.AsNoTracking().ToListAsync(),
                    "Id",
                    "Name"
                );

                return View(model);
            }

            // =========================================================
            // 2) Duplicate NationalCode Check
            // =========================================================

            var nationalCode = (model.NationalCode ?? "").Trim();

            if (!string.IsNullOrWhiteSpace(nationalCode))
            {
                var existingStudent = await _db.Students
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .AnyAsync(s => s.NationalCode == nationalCode);

                if (existingStudent)
                {
                    TempData["NotifyJson"] = JsonSerializer.Serialize(new
                    {
                        type = "error",
                        message = "کد ملی وارد شده قبلاً ثبت شده است. لطفاً کد ملی صحیح وارد کنید."
                    });

                    ViewBag.Classes = new SelectList(
                        await _db.Classes.AsNoTracking().ToListAsync(),
                        "Id",
                        "Name"
                    );

                    return View(model);
                }
            }

            // =========================================================
            // 3) Parse Shamsi Dates
            // =========================================================

            DateTime? birthDate = null;
            DateTime? entryDate = null;

            if (!string.IsNullOrWhiteSpace(model.BirthDateShamsi))
            {
                if (!_dateTimeService.TryParsePersianDate(
                        model.BirthDateShamsi.Trim(),
                        out var bd))
                {
                    ModelState.AddModelError(
                        nameof(model.BirthDateShamsi),
                        "فرمت تاریخ تولد نامعتبر است"
                    );
                }
                else
                {
                    birthDate = bd;
                }
            }

            if (!string.IsNullOrWhiteSpace(model.EntryDateShamsi))
            {
                if (!_dateTimeService.TryParsePersianDate(
                        model.EntryDateShamsi.Trim(),
                        out var ed))
                {
                    ModelState.AddModelError(
                        nameof(model.EntryDateShamsi),
                        "فرمت تاریخ ورود نامعتبر است"
                    );
                }
                else
                {
                    entryDate = ed;
                }
            }

            if (!ModelState.IsValid)
            {
                var details = CollectModelErrors();

                TempData["NotifyJson"] = JsonSerializer.Serialize(new
                {
                    type = "error",
                    message = string.IsNullOrWhiteSpace(details)
                        ? "فرم شامل خطا است."
                        : $"فرم شامل خطا است: {details}"
                });

                ViewBag.Classes = new SelectList(
                    await _db.Classes.AsNoTracking().ToListAsync(),
                    "Id",
                    "Name"
                );

                return View(model);
            }

            // =========================================================
            // 4) Validate Tuition / Payment Rules
            // =========================================================

            var approved = model.ApprovedSixMonthTuition ?? 0m;
            var initialPayment = model.InitialPaymentAmount ?? 0m;

            var hasTuitionYear = model.TuitionPersianYear.HasValue;
            var hasTuitionHalfYear = model.TuitionHalfYear.HasValue;

            // انتخاب کامل دوره مالی
            var hasCompleteTuitionPeriod =
                hasTuitionYear && hasTuitionHalfYear;

            // آیا کاربر مبلغ شهریه یا پرداخت اولیه وارد کرده است؟
            var hasFinancialAmount =
                model.ApprovedSixMonthTuition.HasValue ||
                model.InitialPaymentAmount.HasValue;

            // آیا باید مصوبه دوره ثبت شود؟
            var shouldCreateTuitionPeriod =
                hasCompleteTuitionPeriod &&
                model.ApprovedSixMonthTuition.HasValue;

            // ---------------------------------------------------------
            // Validate Amounts
            // ---------------------------------------------------------

            if (approved < 0)
            {
                ModelState.AddModelError(
                    nameof(model.ApprovedSixMonthTuition),
                    "مبلغ شهریه نمی‌تواند منفی باشد."
                );
            }

            if (initialPayment < 0)
            {
                ModelState.AddModelError(
                    nameof(model.InitialPaymentAmount),
                    "مبلغ پرداخت اولیه نمی‌تواند منفی باشد."
                );
            }

            // ---------------------------------------------------------
            // Validate Tuition Period
            // ---------------------------------------------------------

            if (hasFinancialAmount && !hasTuitionYear)
            {
                ModelState.AddModelError(
                    nameof(model.TuitionPersianYear),
                    "برای ثبت شهریه یا پرداخت اولیه، انتخاب سال شمسی الزامی است."
                );
            }

            if (hasFinancialAmount && !hasTuitionHalfYear)
            {
                ModelState.AddModelError(
                    nameof(model.TuitionHalfYear),
                    "برای ثبت شهریه یا پرداخت اولیه، انتخاب دوره شش‌ماهه الزامی است."
                );
            }

            if (hasTuitionYear && !hasTuitionHalfYear)
            {
                ModelState.AddModelError(
                    nameof(model.TuitionHalfYear),
                    "لطفاً دوره شش‌ماهه شهریه را مشخص کنید."
                );
            }

            if (!hasTuitionYear && hasTuitionHalfYear)
            {
                ModelState.AddModelError(
                    nameof(model.TuitionPersianYear),
                    "لطفاً سال شمسی شهریه را مشخص کنید."
                );
            }

            if (hasTuitionYear &&
                (model.TuitionPersianYear!.Value < 1300 ||
                 model.TuitionPersianYear.Value > 1500))
            {
                ModelState.AddModelError(
                    nameof(model.TuitionPersianYear),
                    "سال شمسی شهریه معتبر نیست."
                );
            }

            if (hasTuitionHalfYear &&
                model.TuitionHalfYear!.Value != 1 &&
                model.TuitionHalfYear.Value != 2)
            {
                ModelState.AddModelError(
                    nameof(model.TuitionHalfYear),
                    "دوره شش‌ماهه باید اول یا دوم باشد."
                );
            }

            // ---------------------------------------------------------
            // Validate Initial Payment
            // ---------------------------------------------------------

            if (initialPayment > 0 && approved <= 0)
            {
                ModelState.AddModelError(
                    nameof(model.InitialPaymentAmount),
                    "برای ثبت پرداخت اولیه، ابتدا باید شهریه مصوب مثبت ثبت شود."
                );
            }

            if (approved > 0 && initialPayment > approved)
            {
                ModelState.AddModelError(
                    nameof(model.InitialPaymentAmount),
                    "مبلغ پرداخت اولیه نمی‌تواند بیشتر از شهریه مصوب باشد."
                );
            }

            // ---------------------------------------------------------
            // Validate Tuition Period Without Approved Amount
            // ---------------------------------------------------------

            if (hasCompleteTuitionPeriod &&
                !model.ApprovedSixMonthTuition.HasValue &&
                initialPayment > 0)
            {
                ModelState.AddModelError(
                    nameof(model.ApprovedSixMonthTuition),
                    "برای ثبت پرداخت اولیه، مبلغ شهریه مصوب را وارد کنید."
                );
            }

            // ---------------------------------------------------------
            // Return Validation Errors
            // ---------------------------------------------------------

            if (!ModelState.IsValid)
            {
                var details = CollectModelErrors();

                TempData["NotifyJson"] = JsonSerializer.Serialize(new
                {
                    type = "error",
                    message = string.IsNullOrWhiteSpace(details)
                        ? "فرم شامل خطا است."
                        : $"فرم شامل خطا است: {details}"
                });

                ViewBag.Classes = new SelectList(
                    await _db.Classes.AsNoTracking().ToListAsync(),
                    "Id",
                    "Name"
                );

                return View(model);
            }

            // =========================================================
            // 5) Photo Upload
            // =========================================================

            string photoPath = "/uploads/students/default.png";

            if (Photo != null && Photo.Length > 0)
            {
                var ext = Path.GetExtension(Photo.FileName).ToLowerInvariant();

                var allowedExt = new[]
                {
            ".jpg",
            ".jpeg",
            ".png",
            ".webp"
        };

                if (!allowedExt.Contains(ext))
                {
                    TempData["NotifyJson"] = JsonSerializer.Serialize(new
                    {
                        type = "error",
                        message = "فرمت تصویر مجاز نیست."
                    });

                    ViewBag.Classes = new SelectList(
                        await _db.Classes.AsNoTracking().ToListAsync(),
                        "Id",
                        "Name"
                    );

                    return View(model);
                }

                var uploads = Path.Combine(
                    _env.WebRootPath!,
                    "uploads",
                    "students"
                );

                Directory.CreateDirectory(uploads);

                var fileName = $"{Guid.NewGuid()}{ext}";
                var filePath = Path.Combine(uploads, fileName);

                await using var fs = new FileStream(
                    filePath,
                    FileMode.Create
                );

                await Photo.CopyToAsync(fs);

                photoPath = $"/uploads/students/{fileName}";
            }

            // =========================================================
            // 6) Create Student + Tuition Period + Initial Payment
            //    All Operations In One Transaction
            // =========================================================

            await using var tx = await _db.Database.BeginTransactionAsync();

            try
            {
                // =====================================================
                // 6-1) Create Student
                // =====================================================

                var student = new Student
                {
                    FirstName = model.FirstName,
                    LastName = model.LastName,
                    FatherName = model.FatherName,
                    SchoolName = model.SchoolName,
                    Grade = model.Grade,
                    CoachName = model.CoachName,
                    NationalCode = nationalCode,

                    BirthDate = birthDate,
                    EntryDate = entryDate,
                    PhotoPath = photoPath,

                    HomeAddress = model.HomeAddress,
                    OwnershipStatus =
                        model.OwnershipStatus ?? OwnershipStatus.Owner,

                    StudentPhone = model.StudentPhone,
                    FatherPhone = model.FatherPhone,
                    MotherPhone = model.MotherPhone,
                    IsParentInEitaa = model.IsParentInEitaa,

                    FatherJob = model.FatherJob,
                    MotherJob = model.MotherJob,

                    LastAverageScore = model.LastAverageScore,
                    LastAverageDescription = model.LastAverageDescription,

                    // =================================================
                    // LEGACY FIELD:
                    // برای سازگاری موقت با بخش‌های قدیمی پروژه
                    // منبع اصلی شهریه StudentTuitionPeriods است.
                    // =================================================

                    ApprovedSixMonthTuition =
                        shouldCreateTuitionPeriod
                            ? model.ApprovedSixMonthTuition
                            : null,

                    // =================================================
                    // END LEGACY FIELD
                    // =================================================

                    WorkgroupName = model.WorkgroupName,

                    ConsentForm = model.ConsentForm,
                    StudentInterviewForm = model.StudentInterviewForm,
                    ParentInterviewForm = model.ParentInterviewForm,
                    TalentTest = model.TalentTest,
                    PsychologyForm = model.PsychologyForm,
                    IQTest = model.IQTest,
                    WarkTest = model.WarkTest,

                    ClassId = model.ClassId,
                    IsActive = model.IsActive
                };

                _db.Students.Add(student);

                await _db.SaveChangesAsync();

                // =====================================================
                // 6-2) Create Student Tuition Period
                // =====================================================

                StudentTuitionPeriod? tuitionPeriod = null;

                if (shouldCreateTuitionPeriod)
                {
                    tuitionPeriod = new StudentTuitionPeriod
                    {
                        StudentId = student.Id,

                        PersianYear =
                            model.TuitionPersianYear!.Value,

                        HalfYear =
                            model.TuitionHalfYear!.Value,

                        ApprovedAmount = approved,

                        ApprovedAt = _dateTimeService.IranNow
                    };

                    _db.Set<StudentTuitionPeriod>().Add(tuitionPeriod);

                    await _db.SaveChangesAsync();
                }

                // =====================================================
                // 6-3) Create Initial Payment
                // =====================================================

                if (initialPayment > 0)
                {
                    // طبق اعتبارسنجی‌های قبلی، در این حالت
                    // حتماً یک مصوبه معتبر ایجاد شده است.

                    if (tuitionPeriod == null)
                    {
                        throw new InvalidOperationException(
                            "برای ثبت پرداخت اولیه، دوره شهریه معتبر یافت نشد."
                        );
                    }

                    var payment = new StudentPayment
                    {
                        StudentId = student.Id,

                        // NEW: ارتباط مستقیم پرداخت با دوره شهریه
                        StudentTuitionPeriodId = tuitionPeriod.Id,

                        Amount = initialPayment,

                        PaidAt = _dateTimeService.IranNow,

                        Note = "پرداخت اولیه هنگام ثبت دانش‌آموز"
                    };

                    _db.Set<StudentPayment>().Add(payment);

                    await _db.SaveChangesAsync();
                }

                // =====================================================
                // 6-4) Commit Transaction
                // =====================================================

                await tx.CommitAsync();

                TempData["NotifyJson"] = JsonSerializer.Serialize(new
                {
                    type = "success",
                    message = "اطلاعات دانش‌آموز جدید با موفقیت ثبت شد."
                });

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();

                // =====================================================
                // Error Details
                // =====================================================

                var msg = ex.Message;

                if (ex.InnerException != null)
                {
                    msg += " | INNER: " + ex.InnerException.Message;
                }

                TempData["NotifyJson"] = JsonSerializer.Serialize(new
                {
                    type = "error",
                    message = "خطا در ثبت اطلاعات: " + msg
                });

                ViewBag.Classes = new SelectList(
                    await _db.Classes.AsNoTracking().ToListAsync(),
                    "Id",
                    "Name"
                );

                return View(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id, int? tuitionPeriodId = null)
        {
            // =====================================================
            // 1) دریافت اطلاعات دانش‌آموز
            // =====================================================

            var s = await _db.Students
                .IgnoreQueryFilters()
                .Include(x => x.Class)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id);

            if (s == null)
            {
                TempData["ErrorMessage"] = "دانش‌آموز مورد نظر یافت نشد.";
                return RedirectToAction(nameof(Index));
            }

            // =====================================================
            // 2) دریافت تمام دوره‌های شهریه دانش‌آموز
            // =====================================================

            var tuitionPeriodEntities = await _db.Set<StudentTuitionPeriod>()
                .AsNoTracking()
                .Where(p => p.StudentId == id)
                .OrderByDescending(p => p.PersianYear)
                .ThenByDescending(p => p.HalfYear)
                .ToListAsync();

            // =====================================================
            // 3) دریافت پرداخت‌های متعلق به دوره‌ها
            // =====================================================

            var periodIds = tuitionPeriodEntities
                .Select(p => p.Id)
                .ToList();

            var paymentEntities = periodIds.Count == 0
                ? new List<StudentPayment>()
                : await _db.Set<StudentPayment>()
                    .AsNoTracking()
                    .Where(p =>
                        p.StudentId == id &&
                        p.StudentTuitionPeriodId.HasValue &&
                        periodIds.Contains(p.StudentTuitionPeriodId.Value))
                    .OrderByDescending(p => p.PaidAt)
                    .ThenByDescending(p => p.Id)
                    .ToListAsync();

            // =====================================================
            // 4) تبدیل اطلاعات به ViewModel دوره‌ها
            // =====================================================

            var tuitionPeriods = tuitionPeriodEntities
                .Select(period =>
                {
                    var payments = paymentEntities
                        .Where(p => p.StudentTuitionPeriodId == period.Id)
                        .Select(p => new StudentTuitionPaymentViewModel
                        {
                            Id = p.Id,
                            StudentId = p.StudentId,
                            StudentTuitionPeriodId = period.Id,
                            Amount = p.Amount,
                            PaidAt = p.PaidAt,
                            Note = p.Note
                        })
                        .ToList();

                    return new StudentTuitionPeriodViewModel
                    {
                        Id = period.Id,
                        StudentId = period.StudentId,
                        PersianYear = period.PersianYear,
                        HalfYear = period.HalfYear,
                        ApprovedAmount = period.ApprovedAmount,
                        ApprovedAt = period.ApprovedAt,
                        TotalPaid = payments.Sum(p => p.Amount),
                        Payments = payments
                    };
                })
                .ToList();

            // =====================================================
            // 5) انتخاب دوره شهریه
            // =====================================================

            StudentTuitionPeriodViewModel? selectedPeriod = null;

            if (tuitionPeriodId.HasValue)
            {
                selectedPeriod = tuitionPeriods
                    .FirstOrDefault(p => p.Id == tuitionPeriodId.Value);

                if (selectedPeriod == null)
                {
                    TempData["ErrorMessage"] =
                        "دوره شهریه انتخاب‌شده برای این دانش‌آموز معتبر نیست.";

                    return RedirectToAction(nameof(Edit), new { id });
                }
            }
            else
            {
                selectedPeriod = tuitionPeriods.FirstOrDefault();
            }

            // =====================================================
            // 6) محاسبه وضعیت پرداخت دوره انتخاب‌شده
            // =====================================================

            var approved = selectedPeriod?.ApprovedAmount ?? 0m;
            var paidSum = selectedPeriod?.TotalPaid ?? 0m;

            var status =
                approved <= 0m ? PaymentStatus.Unpaid :
                paidSum <= 0m ? PaymentStatus.Unpaid :
                paidSum >= approved ? PaymentStatus.Paid :
                PaymentStatus.InProgress;

            // =====================================================
            // 7) تبدیل تاریخ تولد به اجزای شمسی
            // =====================================================

            (int? by, int? bm, int? bd) = (null, null, null);

            if (s.BirthDate.HasValue)
            {
                var sh = _dateTimeService.ToPersianDate(s.BirthDate);

                if (!string.IsNullOrWhiteSpace(sh))
                {
                    var parts = sh.Split('/');

                    if (parts.Length >= 3 &&
                        int.TryParse(parts[0], out var _by) &&
                        int.TryParse(parts[1], out var _bm) &&
                        int.TryParse(parts[2], out var _bd))
                    {
                        (by, bm, bd) = (_by, _bm, _bd);
                    }
                }
            }

            // =====================================================
            // 8) تبدیل تاریخ ورود به اجزای شمسی
            // =====================================================

            (int? ey, int? em, int? ed) = (null, null, null);

            if (s.EntryDate.HasValue)
            {
                var sh = _dateTimeService.ToPersianDate(s.EntryDate);

                if (!string.IsNullOrWhiteSpace(sh))
                {
                    var parts = sh.Split('/');

                    if (parts.Length >= 3 &&
                        int.TryParse(parts[0], out var _ey) &&
                        int.TryParse(parts[1], out var _em) &&
                        int.TryParse(parts[2], out var _ed))
                    {
                        (ey, em, ed) = (_ey, _em, _ed);
                    }
                }
            }

            // =====================================================
            // 9) تکمیل StudentEditViewModel
            // =====================================================

            var vm = new StudentEditViewModel
            {
                Id = s.Id,

                FirstName = s.FirstName,
                LastName = s.LastName,
                FatherName = s.FatherName,
                SchoolName = s.SchoolName,
                Grade = s.Grade,
                CoachName = s.CoachName,
                NationalCode = s.NationalCode,

                ClassId = s.ClassId,
                PhotoPath = s.PhotoPath,
                InactiveReason = s.InactiveReason,
                WorkgroupName = s.WorkgroupName,

                ConsentForm = s.ConsentForm,
                StudentInterviewForm = s.StudentInterviewForm,
                ParentInterviewForm = s.ParentInterviewForm,
                TalentTest = s.TalentTest,
                PsychologyForm = s.PsychologyForm,
                IQTest = s.IQTest,
                WarkTest = s.WarkTest,

                IsActive = s.IsActive,

                HomeAddress = s.HomeAddress,
                StudentPhone = s.StudentPhone,
                FatherJob = s.FatherJob,
                MotherJob = s.MotherJob,
                FatherPhone = s.FatherPhone,
                MotherPhone = s.MotherPhone,
                OwnershipStatus = s.OwnershipStatus,

                LastAverageScore = s.LastAverageScore,
                LastAverageDescription = s.LastAverageDescription,

                IsParentInEitaa = s.IsParentInEitaa,

                RowVersion = s.RowVersion != null
                    ? Convert.ToBase64String(s.RowVersion)
                    : null,

                // ================================================
                // NEW: اطلاعات مالی دوره انتخاب‌شده
                // ================================================

                SelectedTuitionPeriodId = selectedPeriod?.Id,

                TuitionPersianYear = selectedPeriod?.PersianYear,

                TuitionHalfYear = selectedPeriod?.HalfYear,

                TuitionPeriods = tuitionPeriods,

                ApprovedSixMonthTuition = selectedPeriod?.ApprovedAmount,

                PaidAmountSoFar = paidSum,

                PaymentStatus = status,

                // ================================================
                // تاریخ‌های شمسی
                // ================================================

                BirthYear = by,
                BirthMonth = bm,
                BirthDay = bd,

                EntryYear = ey,
                EntryMonth = em,
                EntryDay = ed,

                BirthDateShamsi = s.BirthDate.HasValue
                    ? _dateTimeService.ToPersianDate(s.BirthDate)
                    : null,

                EntryDateShamsi = s.EntryDate.HasValue
                    ? _dateTimeService.ToPersianDate(s.EntryDate)
                    : null
            };

            // =====================================================
            // 10) NEW: دریافت پرداخت‌های قدیمی فاقد دوره شهریه
            // =====================================================

            // این پرداخت‌ها در StudentPayments وجود دارند،
            // اما به هیچ StudentTuitionPeriod متصل نیستند.
            //
            // این بخش صرفاً برای نمایش و مدیریت سوابق قدیمی است.
            // مبالغ آن‌ها نباید به پرداخت‌های دوره انتخاب‌شده اضافه شوند.

            vm.LegacyPayments = await _db.StudentPayments
                .AsNoTracking()
                .Where(p =>
                    p.StudentId == id &&
                    p.StudentTuitionPeriodId == null)
                .OrderByDescending(p => p.PaidAt)
                .ThenByDescending(p => p.Id)
                .Select(p => new StudentLegacyPaymentViewModel
                {
                    Id = p.Id,
                    StudentId = p.StudentId,
                    Amount = p.Amount,
                    PaidAt = p.PaidAt,
                    Note = p.Note
                })
                .ToListAsync();

            // =====================================================
            // 11) اطلاعات کلاس‌ها
            // =====================================================

            ViewBag.Classes = new SelectList(
                await _db.Classes.AsNoTracking().ToListAsync(),
                "Id",
                "Name"
            );

            // =====================================================
            // 12) نمایش صفحه ویرایش
            // =====================================================

            return View("Edit", vm);
        }

        // =========================================================
        // POST: Students/Edit
        // ویرایش دانش‌آموز + مدیریت مستقل دوره‌های شهریه
        // =========================================================

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(StudentEditViewModel model)
        {
            // =====================================================
            // Helper: بارگذاری مجدد اطلاعات موردنیاز View
            // =====================================================

            async Task<IActionResult> ReturnWithModelAsync(string errorMessage = "")
            {
                if (!string.IsNullOrWhiteSpace(errorMessage))
                {
                    TempData["ErrorMessage"] = errorMessage;
                }

                var periods = await _db.Set<StudentTuitionPeriod>()
                    .AsNoTracking()
                    .Where(p => p.StudentId == model.Id)
                    .OrderByDescending(p => p.PersianYear)
                    .ThenByDescending(p => p.HalfYear)
                    .ToListAsync();

                var periodIds = periods
                    .Select(p => p.Id)
                    .ToList();

                var payments = periodIds.Count == 0
                    ? new List<StudentPayment>()
                    : await _db.Set<StudentPayment>()
                        .AsNoTracking()
                        .Where(p =>
                            p.StudentId == model.Id &&
                            p.StudentTuitionPeriodId.HasValue &&
                            periodIds.Contains(p.StudentTuitionPeriodId.Value))
                        .ToListAsync();

                model.TuitionPeriods = periods
                    .Select(period =>
                    {
                        var periodPayments = payments
                            .Where(p => p.StudentTuitionPeriodId == period.Id)
                            .Select(p => new StudentTuitionPaymentViewModel
                            {
                                Id = p.Id,
                                StudentId = p.StudentId,
                                StudentTuitionPeriodId = period.Id,
                                Amount = p.Amount,
                                PaidAt = p.PaidAt,
                                Note = p.Note
                            })
                            .ToList();

                        return new StudentTuitionPeriodViewModel
                        {
                            Id = period.Id,
                            StudentId = period.StudentId,
                            PersianYear = period.PersianYear,
                            HalfYear = period.HalfYear,
                            ApprovedAmount = period.ApprovedAmount,
                            ApprovedAt = period.ApprovedAt,
                            TotalPaid = periodPayments.Sum(p => p.Amount),
                            Payments = periodPayments
                        };
                    })
                    .ToList();

                var selectedPeriod = model.TuitionPeriods
                    .FirstOrDefault(p => p.Id == model.SelectedTuitionPeriodId);

                // اگر کاربر در حال ایجاد دوره جدید باشد،
                // مبالغ واردشده نباید بازنویسی شوند.
                if (selectedPeriod != null)
                {
                    model.PaidAmountSoFar = selectedPeriod.TotalPaid;
                }
                else
                {
                    model.PaidAmountSoFar = 0m;
                }

                var approved = model.ApprovedSixMonthTuition ?? 0m;
                var paidSum = model.PaidAmountSoFar ?? 0m;

                model.PaymentStatus =
                    approved <= 0m ? PaymentStatus.Unpaid :
                    paidSum <= 0m ? PaymentStatus.Unpaid :
                    paidSum >= approved ? PaymentStatus.Paid :
                    PaymentStatus.InProgress;

                var student = await _db.Students
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Id == model.Id);

                if (student != null)
                {
                    model.PhotoPath = student.PhotoPath;
                }

                ViewBag.Classes = new SelectList(
                    await _db.Classes.AsNoTracking().ToListAsync(),
                    "Id",
                    "Name"
                );

                return View("Edit", model);
            }

            // =====================================================
            // 1) اعتبارسنجی اولیه
            // =====================================================

            if (!ModelState.IsValid)
            {
                return await ReturnWithModelAsync(
                    "فرم معتبر نیست. لطفاً مقادیر را بررسی کنید."
                );
            }

            // =====================================================
            // 2) دریافت دانش‌آموز
            // =====================================================

            var item = await _db.Students
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.Id == model.Id);

            if (item == null)
            {
                TempData["ErrorMessage"] = "دانش‌آموز یافت نشد.";
                return RedirectToAction(nameof(Index));
            }

            // =====================================================
            // 3) کنترل هم‌زمانی
            // =====================================================

            if (!string.IsNullOrWhiteSpace(model.RowVersion))
            {
                try
                {
                    var original = Convert.FromBase64String(model.RowVersion);

                    _db.Entry(item)
                        .Property("RowVersion")
                        .OriginalValue = original;
                }
                catch (FormatException)
                {
                    ModelState.AddModelError(
                        nameof(model.RowVersion),
                        "اطلاعات کنترل هم‌زمانی نامعتبر است."
                    );

                    return await ReturnWithModelAsync();
                }
            }

            // =====================================================
            // 4) اعتبارسنجی تاریخ‌های شمسی
            // =====================================================

            DateTime? birthDate = null;
            DateTime? entryDate = null;

            if (!string.IsNullOrWhiteSpace(model.BirthDateShamsi))
            {
                if (!_dateTimeService.TryParsePersianDate(
                        model.BirthDateShamsi.Trim(),
                        out var bd))
                {
                    ModelState.AddModelError(
                        nameof(model.BirthDateShamsi),
                        "تاریخ تولد نامعتبر است."
                    );

                    return await ReturnWithModelAsync();
                }

                birthDate = bd;
            }
            else if (
                model.BirthYear.HasValue ||
                model.BirthMonth.HasValue ||
                model.BirthDay.HasValue)
            {
                var sh =
                    $"{model.BirthYear}/{model.BirthMonth}/{model.BirthDay}";

                if (!_dateTimeService.TryParsePersianDate(sh, out var bd))
                {
                    ModelState.AddModelError(
                        nameof(model.BirthDateShamsi),
                        "تاریخ تولد نامعتبر است."
                    );

                    return await ReturnWithModelAsync();
                }

                birthDate = bd;
            }

            if (!string.IsNullOrWhiteSpace(model.EntryDateShamsi))
            {
                if (!_dateTimeService.TryParsePersianDate(
                        model.EntryDateShamsi.Trim(),
                        out var ed))
                {
                    ModelState.AddModelError(
                        nameof(model.EntryDateShamsi),
                        "تاریخ ورود نامعتبر است."
                    );

                    return await ReturnWithModelAsync();
                }

                entryDate = ed;
            }
            else if (
                model.EntryYear.HasValue ||
                model.EntryMonth.HasValue ||
                model.EntryDay.HasValue)
            {
                var sh =
                    $"{model.EntryYear}/{model.EntryMonth}/{model.EntryDay}";

                if (!_dateTimeService.TryParsePersianDate(sh, out var ed))
                {
                    ModelState.AddModelError(
                        nameof(model.EntryDateShamsi),
                        "تاریخ ورود نامعتبر است."
                    );

                    return await ReturnWithModelAsync();
                }

                entryDate = ed;
            }

            // =====================================================
            // 5) اعتبارسنجی کد ملی
            // =====================================================

            var nationalCode = (model.NationalCode ?? "").Trim();

            if (model.IsActive &&
                !string.IsNullOrWhiteSpace(nationalCode))
            {
                var existsActiveSame = await _db.Students
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .AnyAsync(x =>
                        x.Id != item.Id &&
                        x.IsActive &&
                        x.NationalCode == nationalCode);

                if (existsActiveSame)
                {
                    ModelState.AddModelError(
                        nameof(model.NationalCode),
                        "کد ملی وارد شده برای یک دانش‌آموز فعال دیگر ثبت شده است."
                    );

                    return await ReturnWithModelAsync();
                }
            }

            // =====================================================
            // 6) اعتبارسنجی شهریه و پرداخت جدید
            // =====================================================

            var approved = model.ApprovedSixMonthTuition ?? 0m;
            var newPayment = model.NewPaymentAmount ?? 0m;

            if (approved < 0m)
            {
                ModelState.AddModelError(
                    nameof(model.ApprovedSixMonthTuition),
                    "شهریه مصوب نمی‌تواند منفی باشد."
                );
            }

            if (newPayment < 0m)
            {
                ModelState.AddModelError(
                    nameof(model.NewPaymentAmount),
                    "مبلغ پرداخت جدید نمی‌تواند منفی باشد."
                );
            }

            // =====================================================
            // 7) شناسایی دوره انتخاب‌شده
            // =====================================================

            StudentTuitionPeriod? selectedPeriodEntity = null;

            if (model.SelectedTuitionPeriodId.HasValue)
            {
                selectedPeriodEntity = await _db.Set<StudentTuitionPeriod>()
                    .FirstOrDefaultAsync(p =>
                        p.Id == model.SelectedTuitionPeriodId.Value &&
                        p.StudentId == item.Id);

                if (selectedPeriodEntity == null)
                {
                    ModelState.AddModelError(
                        nameof(model.SelectedTuitionPeriodId),
                        "دوره شهریه انتخاب‌شده معتبر نیست."
                    );
                }
            }

            // =====================================================
            // 8) بررسی ایجاد دوره جدید
            // =====================================================

            var hasYear = model.TuitionPersianYear.HasValue;
            var hasHalfYear = model.TuitionHalfYear.HasValue;

            var hasFinancialInput =
                model.ApprovedSixMonthTuition.HasValue ||
                newPayment > 0m;

            var shouldCreateNewPeriod =
                !model.SelectedTuitionPeriodId.HasValue &&
                hasYear &&
                hasHalfYear &&
                model.ApprovedSixMonthTuition.HasValue;

            if (!model.SelectedTuitionPeriodId.HasValue)
            {
                if (hasFinancialInput && !hasYear)
                {
                    ModelState.AddModelError(
                        nameof(model.TuitionPersianYear),
                        "برای ثبت مصوبه، انتخاب سال شمسی الزامی است."
                    );
                }

                if (hasFinancialInput && !hasHalfYear)
                {
                    ModelState.AddModelError(
                        nameof(model.TuitionHalfYear),
                        "برای ثبت مصوبه، انتخاب نیم‌سال الزامی است."
                    );
                }

                if (hasYear && !hasHalfYear)
                {
                    ModelState.AddModelError(
                        nameof(model.TuitionHalfYear),
                        "لطفاً دوره شش‌ماهه را انتخاب کنید."
                    );
                }

                if (!hasYear && hasHalfYear)
                {
                    ModelState.AddModelError(
                        nameof(model.TuitionPersianYear),
                        "لطفاً سال شمسی را مشخص کنید."
                    );
                }
            }

            // =====================================================
            // 9) کنترل دوره تکراری
            // =====================================================

            if (shouldCreateNewPeriod)
            {
                var existsSamePeriod = await _db.Set<StudentTuitionPeriod>()
                    .AsNoTracking()
                    .AnyAsync(p =>
                        p.StudentId == item.Id &&
                        p.PersianYear == model.TuitionPersianYear!.Value &&
                        p.HalfYear == model.TuitionHalfYear!.Value);

                if (existsSamePeriod)
                {
                    ModelState.AddModelError(
                        nameof(model.TuitionHalfYear),
                        "برای این دانش‌آموز، مصوبه شهریه این سال و نیم‌سال قبلاً ثبت شده است."
                    );
                }
            }

            // =====================================================
            // 10) کنترل هویت دوره موجود
            // =====================================================

            if (selectedPeriodEntity != null)
            {
                if (model.TuitionPersianYear.HasValue &&
                    model.TuitionPersianYear.Value !=
                    selectedPeriodEntity.PersianYear)
                {
                    ModelState.AddModelError(
                        nameof(model.TuitionPersianYear),
                        "سال شمسی دوره موجود قابل تغییر نیست. برای سال جدید، مصوبه جدید ایجاد کنید."
                    );
                }

                if (model.TuitionHalfYear.HasValue &&
                    model.TuitionHalfYear.Value !=
                    selectedPeriodEntity.HalfYear)
                {
                    ModelState.AddModelError(
                        nameof(model.TuitionHalfYear),
                        "نیم‌سال دوره موجود قابل تغییر نیست. برای نیم‌سال جدید، مصوبه جدید ایجاد کنید."
                    );
                }
            }

            // =====================================================
            // 11) محاسبه پرداخت‌های همان دوره
            // =====================================================

            decimal paidSoFar = 0m;

            if (selectedPeriodEntity != null)
            {
                paidSoFar = await _db.Set<StudentPayment>()
                    .AsNoTracking()
                    .Where(p =>
                        p.StudentId == item.Id &&
                        p.StudentTuitionPeriodId ==
                            selectedPeriodEntity.Id)
                    .SumAsync(p => (decimal?)p.Amount) ?? 0m;
            }

            // =====================================================
            // 12) کنترل کاهش مبلغ مصوب
            // =====================================================

            if (selectedPeriodEntity != null &&
                approved < paidSoFar)
            {
                ModelState.AddModelError(
                    nameof(model.ApprovedSixMonthTuition),
                    "مبلغ شهریه مصوب نمی‌تواند کمتر از مجموع پرداخت‌های ثبت‌شده این دوره باشد."
                );
            }

            // =====================================================
            // 13) کنترل پرداخت جدید
            // =====================================================

            if (newPayment > 0m)
            {
                if (approved <= 0m)
                {
                    ModelState.AddModelError(
                        nameof(model.NewPaymentAmount),
                        "برای ثبت پرداخت جدید، شهریه مصوب باید بیشتر از صفر باشد."
                    );
                }
                else
                {
                    var remaining = approved - paidSoFar;

                    if (remaining <= 0m)
                    {
                        ModelState.AddModelError(
                            nameof(model.NewPaymentAmount),
                            "شهریه این دوره قبلاً تسویه شده است."
                        );
                    }
                    else if (newPayment > remaining)
                    {
                        ModelState.AddModelError(
                            nameof(model.NewPaymentAmount),
                            "مبلغ پرداخت جدید بیشتر از مانده شهریه این دوره است."
                        );
                    }
                }

                if (selectedPeriodEntity == null &&
                    !shouldCreateNewPeriod)
                {
                    ModelState.AddModelError(
                        nameof(model.SelectedTuitionPeriodId),
                        "برای ثبت پرداخت، ابتدا یک دوره شهریه معتبر انتخاب یا ایجاد کنید."
                    );
                }
            }

            // =====================================================
            // 14) بررسی نهایی اعتبارسنجی
            // =====================================================

            if (!ModelState.IsValid)
            {
                return await ReturnWithModelAsync(
                    "اطلاعات شهریه یا پرداخت معتبر نیست. لطفاً مقادیر را بررسی کنید."
                );
            }

            // =====================================================
            // 15) اعتبارسنجی تصویر جدید
            // =====================================================

            if (model.Photo != null && model.Photo.Length > 0)
            {
                var ext = Path.GetExtension(
                    model.Photo.FileName
                ).ToLowerInvariant();

                var allowed = new[]
                {
            ".jpg",
            ".jpeg",
            ".png",
            ".webp"
        };

                if (!allowed.Contains(ext))
                {
                    ModelState.AddModelError(
                        nameof(model.Photo),
                        "فرمت تصویر مجاز نیست."
                    );

                    return await ReturnWithModelAsync();
                }

                if (model.Photo.Length > 2 * 1024 * 1024)
                {
                    ModelState.AddModelError(
                        nameof(model.Photo),
                        "حجم تصویر نباید بیشتر از ۲ مگابایت باشد."
                    );

                    return await ReturnWithModelAsync();
                }
            }

            // =====================================================
            // 16) Transaction
            // =====================================================

            await using var tx = await _db.Database.BeginTransactionAsync();

            string? uploadedPhotoPath = null;

            try
            {
                // =================================================
                // 16-1) ثبت تصویر جدید
                // =================================================

                if (model.Photo != null && model.Photo.Length > 0)
                {
                    var ext = Path.GetExtension(
                        model.Photo.FileName
                    ).ToLowerInvariant();

                    var uploads = Path.Combine(
                        _env.WebRootPath!,
                        "uploads",
                        "students"
                    );

                    Directory.CreateDirectory(uploads);

                    var fileName = $"{Guid.NewGuid()}{ext}";
                    var path = Path.Combine(uploads, fileName);

                    await using (var fs = new FileStream(
                        path,
                        FileMode.CreateNew))
                    {
                        await model.Photo.CopyToAsync(fs);
                    }

                    uploadedPhotoPath =
                        $"/uploads/students/{fileName}";

                    item.PhotoPath = uploadedPhotoPath;
                }

                // =================================================
                // 16-2) ویرایش اطلاعات اصلی دانش‌آموز
                // =================================================

                item.FirstName = model.FirstName;
                item.LastName = model.LastName;
                item.FatherName = model.FatherName;
                item.SchoolName = model.SchoolName;
                item.Grade = model.Grade;
                item.CoachName = model.CoachName;

                item.NationalCode = nationalCode;
                item.ClassId = model.ClassId;

                item.HomeAddress = model.HomeAddress;

                item.StudentPhone = model.StudentPhone;
                item.FatherPhone = model.FatherPhone;
                item.MotherPhone = model.MotherPhone;

                item.IsParentInEitaa = model.IsParentInEitaa;

                item.FatherJob = model.FatherJob;
                item.MotherJob = model.MotherJob;

                item.LastAverageScore = model.LastAverageScore;
                item.LastAverageDescription =
                    model.LastAverageDescription;

                item.OwnershipStatus =
                    model.OwnershipStatus ?? OwnershipStatus.Owner;

                item.InactiveReason = model.InactiveReason;
                item.WorkgroupName = model.WorkgroupName;

                item.ConsentForm = model.ConsentForm;
                item.StudentInterviewForm =
                    model.StudentInterviewForm;

                item.ParentInterviewForm =
                    model.ParentInterviewForm;

                item.TalentTest = model.TalentTest;
                item.PsychologyForm = model.PsychologyForm;
                item.IQTest = model.IQTest;
                item.WarkTest = model.WarkTest;

                item.IsActive = model.IsActive;

                item.BirthDate = birthDate;
                item.EntryDate = entryDate;

                // =================================================
                // 16-3) ایجاد یا ویرایش مصوبه شهریه
                // =================================================

                StudentTuitionPeriod? targetPeriod =
                    selectedPeriodEntity;

                if (targetPeriod != null)
                {
                    // فقط مبلغ مصوب تغییر می‌کند.
                    // سال و نیم‌سال ثابت باقی می‌مانند.

                    targetPeriod.ApprovedAmount = approved;
                }
                else if (shouldCreateNewPeriod)
                {
                    targetPeriod = new StudentTuitionPeriod
                    {
                        StudentId = item.Id,

                        PersianYear =
                            model.TuitionPersianYear!.Value,

                        HalfYear =
                            model.TuitionHalfYear!.Value,

                        ApprovedAmount = approved,

                        ApprovedAt = _dateTimeService.IranNow
                    };

                    _db.Set<StudentTuitionPeriod>()
                        .Add(targetPeriod);

                    // دریافت شناسه مصوبه جدید
                    await _db.SaveChangesAsync();
                }

                // =================================================
                // 16-4) ثبت پرداخت جدید
                // =================================================

                if (newPayment > 0m)
                {
                    if (targetPeriod == null)
                    {
                        throw new InvalidOperationException(
                            "دوره شهریه معتبر برای ثبت پرداخت یافت نشد."
                        );
                    }

                    var payment = new StudentPayment
                    {
                        StudentId = item.Id,

                        StudentTuitionPeriodId = targetPeriod.Id,

                        Amount = newPayment,

                        PaidAt = _dateTimeService.IranNow,

                        Note = "پرداخت ثبت‌شده از صفحه ویرایش"
                    };

                    _db.Set<StudentPayment>().Add(payment);
                }

                // =================================================
                // 16-5) همگام‌سازی موقت فیلدهای قدیمی Student
                // =================================================

                if (targetPeriod != null)
                {
                    var totalPaid = paidSoFar + newPayment;

                    item.ApprovedSixMonthTuition =
                        targetPeriod.ApprovedAmount;

                    item.PaidAmountSoFar = totalPaid;

                    item.PaymentStatus =
                        targetPeriod.ApprovedAmount <= 0m
                            ? PaymentStatus.Unpaid
                            : totalPaid <= 0m
                                ? PaymentStatus.Unpaid
                                : totalPaid >= targetPeriod.ApprovedAmount
                                    ? PaymentStatus.Paid
                                    : PaymentStatus.InProgress;
                }

                // =================================================
                // 16-6) ذخیره نهایی
                // =================================================

                await _db.SaveChangesAsync();

                await tx.CommitAsync();

                TempData["SuccessMessage"] =
                    "اطلاعات دانش‌آموز با موفقیت ویرایش شد.";

                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateConcurrencyException)
            {
                await tx.RollbackAsync();

                // حذف تصویر جدید در صورت ناموفق بودن ذخیره
                if (!string.IsNullOrWhiteSpace(uploadedPhotoPath))
                {
                    var physicalPath = Path.Combine(
                        _env.WebRootPath!,
                        uploadedPhotoPath.TrimStart('/')
                            .Replace('/', Path.DirectorySeparatorChar)
                    );

                    if (System.IO.File.Exists(physicalPath))
                    {
                        System.IO.File.Delete(physicalPath);
                    }
                }

                return await ReturnWithModelAsync(
                    "این رکورد توسط کاربر دیگری تغییر کرده است. لطفاً صفحه را رفرش کنید و دوباره تلاش کنید."
                );
            }
            catch (Exception)
            {
                await tx.RollbackAsync();

                // حذف تصویر جدید در صورت ناموفق بودن ذخیره
                if (!string.IsNullOrWhiteSpace(uploadedPhotoPath))
                {
                    var physicalPath = Path.Combine(
                        _env.WebRootPath!,
                        uploadedPhotoPath.TrimStart('/')
                            .Replace('/', Path.DirectorySeparatorChar)
                    );

                    if (System.IO.File.Exists(physicalPath))
                    {
                        System.IO.File.Delete(physicalPath);
                    }
                }

                return await ReturnWithModelAsync(
                    "خطا در ویرایش اطلاعات دانش‌آموز یا ثبت شهریه و پرداخت. لطفاً دوباره تلاش کنید."
                );
            }
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(
            Data.VModels.Students.StudentDeleteViewModel model,
            [FromServices] IHubContext<StudentsHub> hub)
        {
            // 1) اعتبارسنجی مدل
            if (!ModelState.IsValid)
            {
                TempData["Notify"] = System.Text.Json.JsonSerializer.Serialize(new
                {
                    Type = "error",
                    Message = "اطلاعات ارسال‌شده نامعتبر است. لطفاً مجدداً تلاش کنید."
                });
                return RedirectToAction(nameof(Index));
            }

            // 2) بازیابی رکورد (از جمله رکوردهای فیلتر شده، در صورت وجود فیلتر سراسری)
            var student = await _db.Students
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.Id == model.Id);

            if (student == null)
            {
                TempData["Notify"] = System.Text.Json.JsonSerializer.Serialize(new
                {
                    Type = "error",
                    Message = "دانش‌آموز مورد نظر یافت نشد."
                });
                return RedirectToAction(nameof(Index));
            }

            // 3) اگر قبلاً غیرفعال شده بود، پیام مناسب بده و کار را ادامه نده
            if (!student.IsActive)
            {
                TempData["Notify"] = System.Text.Json.JsonSerializer.Serialize(new
                {
                    Type = "info",
                    Message = $"دانش‌آموز {student.FirstName} {student.LastName} قبلاً غیرفعال شده است."
                });
                return RedirectToAction(nameof(Index));
            }

            // 4) اعمال تغییرات
            student.IsActive = false;
            student.InactiveReason = model.InactiveReason;
            student.DeletedAt = _dateTimeService.UtcNowOffset;

            // 5) ذخیره‌سازی با هندل استثناها
            try
            {
                await _db.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException ex)
            {
                _logger?.LogError(ex, "Concurrency error while deactivating student {StudentId}", model.Id);
                TempData["Notify"] = System.Text.Json.JsonSerializer.Serialize(new
                {
                    Type = "error",
                    Message = "عملیات به‌دلیل تغییر هم‌زمان داده انجام نشد. لطفاً صفحه را مجدداً بارگذاری و تلاش کنید."
                });
                return RedirectToAction(nameof(Index));
            }
            catch (DbUpdateException ex)
            {
                _logger?.LogError(ex, "Database error while deactivating student {StudentId}", model.Id);
                TempData["Notify"] = System.Text.Json.JsonSerializer.Serialize(new
                {
                    Type = "error",
                    Message = "خطا در ذخیره‌سازی داده رخ داد. لطفاً بعداً مجدداً تلاش کنید."
                });
                return RedirectToAction(nameof(Index));
            }

            // 6) ارسال اعلان real-time به تمام کاربران
            try
            {
                //var total = await _db.Students.CountAsync();
                //var inactive = await _db.Students.CountAsync(x => !x.IsActive);
                //var active = total - inactive;
                var total = await _db.Students
                    .IgnoreQueryFilters()
                    .CountAsync();

                var inactive = await _db.Students
                    .IgnoreQueryFilters()
                    .CountAsync(x => !x.IsActive);

                var active = total - inactive;

                await hub.Clients.All.SendAsync("StudentDeactivated", new
                {
                    id = student.Id,
                    firstName = student.FirstName,
                    lastName = student.LastName,
                    reason = student.InactiveReason,
                    stats = new { total, inactive, active }
                });
            }
            catch (Exception ex)
            {
                _logger?.LogWarning(ex, "Failed to send StudentDeactivated hub message for student {StudentId}", student.Id);
            }

            // 7) پیام موفقیت جهت نمایش در UI
            TempData["Notify"] = System.Text.Json.JsonSerializer.Serialize(new
            {
                Type = "success",
                Message = $"دانش‌آموز {student.FirstName} {student.LastName} با موفقیت غیرفعال شد."
            });

            return RedirectToAction(nameof(Index));
        }

        // ---------------- Restore (POST) ----------------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Restore(int id, [FromServices] IHubContext<StudentsHub> hub)
        {
            if (id <= 0)
            {
                TempData["Notify"] = JsonSerializer.Serialize(new { Type = "error", Message = "درخواست نامعتبر است." });
                return RedirectToAction(nameof(Index));
            }

            try
            {
                var student = await _db.Students.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == id);
                if (student == null)
                {
                    TempData["Notify"] = JsonSerializer.Serialize(new { Type = "error", Message = "دانش‌آموز مورد نظر یافت نشد." });
                    return RedirectToAction(nameof(Index));
                }

                student.IsActive = true;
                // اگر خواستی InactiveReason پاک شود: student.InactiveReason = null;
                student.DeletedAt = null;
                student.DeletedBy = User?.Identity?.Name;

                _db.Students.Update(student);
                await _db.SaveChangesAsync();

                var dto = new
                {
                    id = student.Id,
                    firstName = student.FirstName,
                    lastName = student.LastName,
                    isActive = student.IsActive,
                    inactiveReason = student.InactiveReason ?? ""
                };

                try
                {
                    await hub.Clients.All.SendAsync("StudentRestored", dto);
                }
                catch (Exception hubEx)
                {
                    _logger?.LogError(hubEx, "Failed to send StudentRestored via hub for Id:{Id}", student.Id);
                }

                TempData["Notify"] = JsonSerializer.Serialize(new { Type = "success", Message = "دانش‌آموز با موفقیت فعال شد." });
                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Exception in Restore for Id: {Id}", id);
                TempData["Notify"] = JsonSerializer.Serialize(new { Type = "error", Message = "خطا در فعال‌سازی مجدد." });
                return RedirectToAction(nameof(Index));
            }
        }

        // ---------------- Hard Delete (POST) ----------------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> HardDelete(int id)
        {
            var item = await _db.Students.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == id);
            if (item == null)
            {
                TempData["ErrorMessage"] = "دانش‌آموز یافت نشد.";
                return RedirectToAction(nameof(Archive));
            }

            try
            {
                _db.Students.Remove(item);
                await _db.SaveChangesAsync();

                await _hub.Clients.All.SendAsync("StudentHardDeleted", new { id = id });

                TempData["SuccessMessage"] = "دانش‌آموز به‌صورت دائمی حذف شد.";
                return RedirectToAction(nameof(Archive));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error hard-deleting student {Id}", id);
                TempData["ErrorMessage"] = "خطا در حذف دائمی.";
                return RedirectToAction(nameof(Archive));
            }
        }

        private object MapToDto(Student s)
        {
            return new
            {
                id = s.Id,
                firstName = s.FirstName,
                lastName = s.LastName,
                fatherName = s.FatherName,
                nationalCode = s.NationalCode,
                grade = s.Grade,
                schoolName = s.SchoolName,
                coachName = s.CoachName,
                photo = s.PhotoPath ?? "/uploads/students/default.png",
                isActive = s.IsActive,
                className = s.Class != null ? s.Class.Name : "",
                paymentStatus = (byte)s.PaymentStatus,
                entryDateShamsi = _dateTimeService.ToPersianDate(s.EntryDate),
                birthDateShamsi = _dateTimeService.ToPersianDate(s.BirthDate)
            };
        }

        // ---------------- گزارش گیری بر اساس کد ملی دانش آموز ----------------
        [HttpGet]
        public async Task<IActionResult> ReportDataByNationalCode(string nationalCode)
        {
            nationalCode = (nationalCode ?? "").Trim();

            if (string.IsNullOrWhiteSpace(nationalCode))
                return BadRequest(new { ok = false, message = "کد ملی ارسال نشده است." });

            var s = await _db.Students
                .Include(x => x.Class)
                .AsNoTracking()
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(x => x.NationalCode == nationalCode);

            if (s == null)
                return NotFound(new { ok = false, message = "دانش‌آموزی با این کد ملی یافت نشد." });

            // ---- تبدیل enum ها به متن ----
            string paymentStatusText = s.PaymentStatus switch
            {
                PaymentStatus.Paid => "پرداخت شده",
                PaymentStatus.InProgress => "در حال پرداخت",
                _ => "پرداخت نشده"
            };

            string ownershipStatusText = s.OwnershipStatus switch
            {
                OwnershipStatus.Owner => "مالک",
                OwnershipStatus.Tenant => "مستأجر",
                _ => "ثبت نشده"
            };

            // ---- خروجی نهایی سازگار با JS ----
            return Ok(new
            {
                ok = true,
                payload = new
                {
                    student = new
                    {
                        id = s.Id,
                        fullName = $"{s.FirstName} {s.LastName}",
                        status = s.IsActive ? "فعال" : "غیرفعال",

                        birthDateShamsi = _dateTimeService.ToPersianDate(s.BirthDate),
                        entryDateShamsi = _dateTimeService.ToPersianDate(s.EntryDate),

                        grade = s.Grade,
                        schoolName = s.SchoolName,
                        coachName = s.CoachName,
                        nationalCode = s.NationalCode,
                        inactiveReason = s.InactiveReason,

                        // 💰 شهریه
                        paymentStatusText = paymentStatusText,
                        approvedSixMonthTuitionText = s.ApprovedSixMonthTuition.HasValue
                            ? $"{s.ApprovedSixMonthTuition.Value:N0} تومان"
                            : "ثبت نشده",

                        paidAmountSoFarText = s.PaidAmountSoFar.HasValue
                            ? $"{s.PaidAmountSoFar.Value:N0} تومان"
                            : "ثبت نشده",

                        // ℹ️ اطلاعات تکمیلی
                        ownershipStatusText = ownershipStatusText,
                        studentPhone = s.StudentPhone,
                        fatherPhone = s.FatherPhone,
                        motherPhone = s.MotherPhone,
                        fatherJob = s.FatherJob,
                        motherJob = s.MotherJob,
                        lastAverageScore = s.LastAverageScore,
                        lastAverageDescription = s.LastAverageDescription,
                        homeAddress = s.HomeAddress,

                        // 🌐 شبکه اجتماعی
                        isParentInEitaaText = s.IsParentInEitaa ? "عضو هستند" : "عضو نیستند",

                        // 🖼️ تصویر
                        photoSrc = string.IsNullOrWhiteSpace(s.PhotoPath)
                            ? "/uploads/students/default.png"
                            : s.PhotoPath,

                        // 🧾 فرم‌ها (JS دقیقاً اینجا را می‌خواند)
                        forms = new[]
                        {
                    new { label = "فرم تعهدنامه", value = s.ConsentForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
                    new { label = "فرم مصاحبه دانش‌آموز", value = s.StudentInterviewForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
                    new { label = "فرم مصاحبه والدین", value = s.ParentInterviewForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
                    new { label = "آزمون استعدادیابی", value = s.TalentTest == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
                    new { label = "فرم روانشناسی", value = s.PsychologyForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
                    new { label = "آزمون هوش", value = s.IQTest == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
                    new { label = "آزمون وارک", value = s.WarkTest == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
                }
                    }
                }
            });
        }

        [HttpGet]
        public async Task<IActionResult> ReportDataByStudentId(int id)
        {
            var s = await _db.Students
                .IgnoreQueryFilters()
                .Include(x => x.Class)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id);

            if (s == null)
                return Json(new { ok = false, message = "دانش‌آموز یافت نشد." });

            // ✅ منبع حقیقت پرداخت
            var paidSum = await _db.StudentPayments
                .AsNoTracking()
                .Where(p => p.StudentId == id)
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;

            var approved = s.ApprovedSixMonthTuition ?? 0m;

            // محاسبه وضعیت
            string paymentStatusText;
            if (approved <= 0 || paidSum <= 0) paymentStatusText = "پرداخت نشده";
            else if (paidSum >= approved) paymentStatusText = "پرداخت شده";
            else paymentStatusText = "در حال پرداخت";

            var clampedPaid = (approved > 0 && paidSum > approved) ? approved : paidSum;

            return Json(new
            {
                ok = true,
                payload = new
                {
                    student = new
                    {
                        fullName = (s.FirstName + " " + s.LastName).Trim(),
                        status = s.IsActive ? "فعال" : "غیرفعال",
                        birthDateShamsi = _dateTimeService.ToPersianDate(s.BirthDate),
                        entryDateShamsi = _dateTimeService.ToPersianDate(s.EntryDate),
                        grade = s.Grade,
                        schoolName = s.SchoolName,
                        coachName = s.CoachName,
                        nationalCode = s.NationalCode,
                        inactiveReason = s.InactiveReason,

                        // ✅ پرداخت محاسبه‌ای
                        paymentStatusText = paymentStatusText,
                        approvedSixMonthTuition = approved > 0 ? approved : (decimal?)null,
                        paidAmountSoFar = clampedPaid > 0 ? clampedPaid : (decimal?)null,

                        ownershipStatusText = s.OwnershipStatus == OwnershipStatus.Owner ? "مالک" : "مستأجر",
                        studentPhone = s.StudentPhone,
                        fatherPhone = s.FatherPhone,
                        motherPhone = s.MotherPhone,
                        fatherJob = s.FatherJob,
                        motherJob = s.MotherJob,
                        lastAverageScore = s.LastAverageScore,
                        lastAverageDescription = s.LastAverageDescription,
                        homeAddress = s.HomeAddress,
                        isParentInEitaaText = s.IsParentInEitaa ? "عضو هستند" : "عضو نیستند",
                        photo = string.IsNullOrWhiteSpace(s.PhotoPath) ? "/uploads/students/default.png" : s.PhotoPath
                    },
                    forms = new[]
                    {
                new { label = "فرم تعهدنامه", value = (s.ConsentForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده") },
                new { label = "فرم مصاحبه دانش‌آموز", value = (s.StudentInterviewForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده") },
                new { label = "فرم مصاحبه والدین", value = (s.ParentInterviewForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده") },
                new { label = "آزمون استعدادیابی", value = (s.TalentTest == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده") },
                new { label = "فرم روانشناسی", value = (s.PsychologyForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده") },
                new { label = "آزمون هوش", value = (s.IQTest == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده") },
                new { label = "آزمون وارک", value = (s.WarkTest == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده") }
            }
                }
            });
        }

        // ---------------- لیست/جستجو برای انتخاب دانش‌آموز داخل Swal ----------------
        [HttpGet]
        public async Task<IActionResult> StudentsLookup(string? q)
        {
            q = (q ?? "").Trim();

            if (q.Length < 2)
                return Ok(new { ok = true, items = Array.Empty<object>() });

            var items = await _db.Students
                .AsNoTracking()
                .IgnoreQueryFilters()
                .Where(s =>
                    (s.FirstName + " " + s.LastName).Contains(q) ||
                    (s.NationalCode ?? "").Contains(q))
                .OrderBy(s => s.LastName).ThenBy(s => s.FirstName)
                .Select(s => new
                {
                    nationalCode = s.NationalCode,
                    fullName = (s.FirstName ?? "") + " " + (s.LastName ?? "")
                })
                .Take(30)
                .ToListAsync();

            return Ok(new { ok = true, items });
        }

        // ---------------- متد مربوط به محاسبه پرداختی ها و هزینه های دانش آموز ----------------
        private async Task SyncStudentPaymentFieldsAsync(Student student)
        {
            var approved = student.ApprovedSixMonthTuition ?? 0m;

            var paidSum = await _db.StudentPayments
                .Where(p => p.StudentId == student.Id)
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;

            // clamp
            var clampedPaid = approved > 0 ? Math.Min(paidSum, approved) : 0m;

            student.PaidAmountSoFar = approved > 0 ? clampedPaid : null;

            if (approved <= 0m) student.PaymentStatus = PaymentStatus.Unpaid;
            else if (paidSum <= 0m) student.PaymentStatus = PaymentStatus.Unpaid;
            else if (paidSum >= approved) student.PaymentStatus = PaymentStatus.Paid;
            else student.PaymentStatus = PaymentStatus.InProgress;
        }

        // ---------------- StudentPayments متد مربوط به حذف فیزیکی و دائم سابقه پرداخت مشخص از جدول ----------------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteStudentPayment(long paymentId, int studentId)
        {
            if (paymentId <= 0 || studentId <= 0)
            {
                return Json(new
                {
                    success = false,
                    message = "شناسه پرداخت یا دانش‌آموز معتبر نیست."
                });
            }

            var student = await _db.Students
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.Id == studentId);

            if (student == null)
            {
                return Json(new
                {
                    success = false,
                    message = "دانش‌آموز مورد نظر یافت نشد."
                });
            }

            var payment = await _db.StudentPayments
                .FirstOrDefaultAsync(p =>
                    p.Id == paymentId &&
                    p.StudentId == studentId);

            if (payment == null)
            {
                return Json(new
                {
                    success = false,
                    message = "سابقه پرداخت مورد نظر یافت نشد."
                });
            }

            var periodId = payment.StudentTuitionPeriodId;

            if (periodId.HasValue)
            {
                var periodExists = await _db.StudentTuitionPeriods
                    .AsNoTracking()
                    .AnyAsync(p =>
                        p.Id == periodId.Value &&
                        p.StudentId == studentId);

                if (!periodExists)
                {
                    return Json(new
                    {
                        success = false,
                        message = "دوره شهریه مرتبط با این پرداخت معتبر نیست."
                    });
                }
            }

            await using var transaction =
                await _db.Database.BeginTransactionAsync();

            try
            {
                _db.StudentPayments.Remove(payment);

                await _db.SaveChangesAsync();

                decimal approved = 0m;
                decimal paid = 0m;

                if (periodId.HasValue)
                {
                    var period = await _db.StudentTuitionPeriods
                        .AsNoTracking()
                        .FirstAsync(p =>
                            p.Id == periodId.Value &&
                            p.StudentId == studentId);

                    approved = period.ApprovedAmount;

                    paid = await _db.StudentPayments
                        .AsNoTracking()
                        .Where(p =>
                            p.StudentId == studentId &&
                            p.StudentTuitionPeriodId == periodId.Value)
                        .SumAsync(p => (decimal?)p.Amount) ?? 0m;
                }

                // هماهنگ‌سازی فیلدهای قدیمی Student
                // فقط بر اساس آخرین دوره ثبت‌شده

                var latestPeriod = await _db.StudentTuitionPeriods
                    .AsNoTracking()
                    .Where(p => p.StudentId == studentId)
                    .OrderByDescending(p => p.PersianYear)
                    .ThenByDescending(p => p.HalfYear)
                    .FirstOrDefaultAsync();

                if (latestPeriod != null)
                {
                    var latestPaid = await _db.StudentPayments
                        .AsNoTracking()
                        .Where(p =>
                            p.StudentId == studentId &&
                            p.StudentTuitionPeriodId == latestPeriod.Id)
                        .SumAsync(p => (decimal?)p.Amount) ?? 0m;

                    student.ApprovedSixMonthTuition =
                        latestPeriod.ApprovedAmount;

                    student.PaidAmountSoFar = latestPaid;

                    student.PaymentStatus =
                        latestPeriod.ApprovedAmount <= 0m || latestPaid <= 0m
                            ? PaymentStatus.Unpaid
                            : latestPaid >= latestPeriod.ApprovedAmount
                                ? PaymentStatus.Paid
                                : PaymentStatus.InProgress;
                }
                else
                {
                    student.ApprovedSixMonthTuition = null;
                    student.PaidAmountSoFar = null;
                    student.PaymentStatus = PaymentStatus.Unpaid;
                }

                await _db.SaveChangesAsync();

                await transaction.CommitAsync();

                return Json(new
                {
                    success = true,
                    message = "سابقه پرداخت با موفقیت حذف شد.",
                    periodId,
                    approved,
                    paid,
                    remaining = Math.Max(approved - paid, 0m),
                    paymentStatus =
                        approved <= 0m || paid <= 0m
                            ? "پرداخت نشده"
                            : paid >= approved
                                ? "پرداخت شده"
                                : "در حال پرداخت"
                });
            }
            catch (DbUpdateConcurrencyException)
            {
                await transaction.RollbackAsync();

                return Json(new
                {
                    success = false,
                    message = "این پرداخت توسط کاربر دیگری تغییر کرده است. صفحه را به‌روزرسانی کنید."
                });
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();

                return Json(new
                {
                    success = false,
                    message = "خطا در حذف سابقه پرداخت. لطفاً دوباره تلاش کنید."
                });
            }
        }

    }

    //public class StudentsController : Controller
    //{
    //    private readonly ApplicationDbContext _db;
    //    private readonly IWebHostEnvironment _env;
    //    private readonly ILogger<StudentsController> _logger;
    //    private readonly IHubContext<StudentsHub> _hub; // StudentsHub: نام Hub شما

    //    public StudentsController(
    //        ApplicationDbContext db,
    //        IWebHostEnvironment env,
    //        ILogger<StudentsController> logger,
    //        IHubContext<StudentsHub> hub)
    //    {
    //        _db = db;
    //        _env = env;
    //        _logger = logger;
    //        _hub = hub;
    //    }

    //    public async Task<IActionResult> Index(int page = 1, int pageSize = 5, string? search = null)
    //    {
    //        if (page < 1) page = 1;
    //        var allowedPageSizes = new[] { 5, 10, 25, 50 };
    //        if (!allowedPageSizes.Contains(pageSize)) pageSize = 5;

    //        // ===== Query پایه =====
    //        var query = _db.Students
    //            .AsNoTracking()
    //            .AsQueryable();

    //        if (!string.IsNullOrWhiteSpace(search))
    //        {
    //            var q = search.Trim();
    //            query = query.Where(s =>
    //                s.FirstName.Contains(q) ||
    //                s.LastName.Contains(q) ||
    //                (s.NationalCode ?? "").Contains(q)
    //            );
    //        }

    //        // ===== آمار کل سیستم (IgnoreQueryFilters) =====
    //        var totalStudents = await _db.Students.IgnoreQueryFilters().CountAsync();
    //        var inactiveStudents = await _db.Students.IgnoreQueryFilters().CountAsync(s => !s.IsActive);

    //        // ===== تعداد آیتم‌های همین لیست (با search) =====
    //        var totalCountForList = await query.CountAsync();

    //        var totalPages = (int)Math.Ceiling(totalCountForList / (double)pageSize);
    //        if (totalPages == 0) totalPages = 1;
    //        if (page > totalPages) page = totalPages;

    //        // ===== صفحه فعلی: فقط فیلدهای لازم =====
    //        var pageItems = await query
    //            .OrderBy(s => s.LastName)
    //            .Skip((page - 1) * pageSize)
    //            .Take(pageSize)
    //            .Select(s => new
    //            {
    //                s.Id,
    //                s.PhotoPath,
    //                s.FirstName,
    //                s.LastName,
    //                s.NationalCode,
    //                s.Grade,
    //                s.SchoolName,
    //                s.CoachName,
    //                s.IsActive,
    //                s.InactiveReason,
    //                s.EntryDate,
    //                s.BirthDate,
    //                s.WorkgroupName,
    //                s.ConsentForm,
    //                s.StudentInterviewForm,
    //                s.ParentInterviewForm,
    //                s.TalentTest,
    //                s.PsychologyForm,
    //                s.IQTest,
    //                s.WarkTest,

    //                s.HomeAddress,
    //                s.StudentPhone,
    //                s.FatherPhone,
    //                s.MotherPhone,
    //                s.IsParentInEitaa,
    //                s.FatherJob,
    //                s.MotherJob,
    //                s.OwnershipStatus,
    //                s.LastAverageScore,
    //                s.LastAverageDescription,

    //                s.ApprovedSixMonthTuition,

    //                // اگر Navigation Class دارید:
    //                ClassName = s.Class != null ? s.Class.Name : "",
    //                s.ClassId,
    //            })
    //            .ToListAsync();

    //        // ===== فقط StudentId های همین صفحه =====
    //        var ids = pageItems.Select(x => x.Id).ToList();

    //        // ===== Aggregate پرداخت‌ها برای همین صفحه (یک Query) =====
    //        var paidMap = await _db.StudentPayments
    //            .AsNoTracking()
    //            .Where(p => ids.Contains(p.StudentId))
    //            .GroupBy(p => p.StudentId)
    //            .Select(g => new
    //            {
    //                StudentId = g.Key,
    //                PaidSum = g.Sum(x => (decimal?)x.Amount) ?? 0m
    //            })
    //            .ToDictionaryAsync(x => x.StudentId, x => x.PaidSum);

    //        // ===== ساخت VM + محاسبه وضعیت پرداخت در حافظه =====
    //        var students = pageItems.Select(s =>
    //        {
    //            var approved = s.ApprovedSixMonthTuition ?? 0m;
    //            paidMap.TryGetValue(s.Id, out var paidSum);

    //            // clamp برای نمایش
    //            var clampedPaid = (approved > 0 && paidSum > approved) ? approved : paidSum;
    //            decimal? paidSoFarNullable = clampedPaid > 0 ? clampedPaid : null;

    //            PaymentStatus status;
    //            if (approved <= 0)
    //                status = PaymentStatus.Unpaid;
    //            else if (clampedPaid <= 0)
    //                status = PaymentStatus.Unpaid;
    //            else if (clampedPaid >= approved)
    //                status = PaymentStatus.Paid;
    //            else
    //                status = PaymentStatus.InProgress;

    //            return new StudentListItemViewModel
    //            {
    //                Id = s.Id,
    //                Photo = s.PhotoPath ?? "/uploads/students/default.png",
    //                FirstName = s.FirstName,
    //                LastName = s.LastName,
    //                NationalCode = s.NationalCode,
    //                Grade = s.Grade,
    //                SchoolName = s.SchoolName,
    //                CoachName = s.CoachName,
    //                IsActive = s.IsActive,
    //                InactiveReason = s.InactiveReason,
    //                ClassId = s.ClassId,
    //                ClassName = s.ClassName,

    //                EntryDateShamsi = PersianDateConverter.ToShamsiString(s.EntryDate),
    //                BirthDateShamsi = PersianDateConverter.ToShamsiString(s.BirthDate),
    //                WorkgroupName = s.WorkgroupName,

    //                ConsentForm = s.ConsentForm,
    //                StudentInterviewForm = s.StudentInterviewForm,
    //                ParentInterviewForm = s.ParentInterviewForm,
    //                TalentTest = s.TalentTest,
    //                PsychologyForm = s.PsychologyForm,
    //                IQTest = s.IQTest,
    //                WarkTest = s.WarkTest,

    //                HomeAddress = s.HomeAddress,
    //                StudentPhone = s.StudentPhone,
    //                FatherPhone = s.FatherPhone,
    //                MotherPhone = s.MotherPhone,
    //                IsParentInEitaa = s.IsParentInEitaa,
    //                FatherJob = s.FatherJob,
    //                MotherJob = s.MotherJob,
    //                OwnershipStatus = s.OwnershipStatus,
    //                LastAverageScore = s.LastAverageScore,
    //                LastAverageDescription = s.LastAverageDescription,

    //                // ✅ منبع حقیقت: StudentPayments
    //                ApprovedSixMonthTuition = s.ApprovedSixMonthTuition,
    //                PaidAmountSoFar = paidSoFarNullable,
    //                PaymentStatus = status
    //            };
    //        }).ToList();

    //        var vm = new StudentsIndexViewModel
    //        {
    //            Students = students,
    //            TotalStudents = totalStudents,
    //            InactiveStudents = inactiveStudents,
    //            Page = page,
    //            PageSize = pageSize,
    //            TotalPages = totalPages,
    //            Search = search
    //        };

    //        if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
    //            return PartialView("Index", vm);

    //        return View(vm);
    //    }

    //    [HttpGet]
    //    public async Task<IActionResult> ListPaged(int page = 1, int pageSize = 5)
    //    {
    //        var totalCount = await _db.Students.CountAsync();
    //        var inactiveCount = await _db.Students.CountAsync(s => !s.IsActive);

    //        var entities = await _db.Students
    //            .Include(s => s.Class)
    //            .OrderBy(s => s.LastName)
    //            .Skip((page - 1) * pageSize)
    //            .Take(pageSize)
    //            .AsNoTracking()
    //            .ToListAsync();

    //        var students = entities.Select(s => new StudentListItemViewModel
    //        {
    //            Id = s.Id,
    //            Photo = s.PhotoPath ?? "/uploads/students/default.png",
    //            FirstName = s.FirstName,
    //            LastName = s.LastName,
    //            NationalCode = s.NationalCode,
    //            Grade = s.Grade,
    //            SchoolName = s.SchoolName,
    //            CoachName = s.CoachName,
    //            IsActive = s.IsActive,
    //            InactiveReason = s.InactiveReason,
    //            ClassId = s.ClassId,
    //            ClassName = s.Class != null ? s.Class.Name : "",
    //            PaymentStatus = s.PaymentStatus,
    //            EntryDateShamsi = PersianDateConverter.ToShamsiString(s.EntryDate),
    //            BirthDateShamsi = PersianDateConverter.ToShamsiString(s.BirthDate)
    //        }).ToList();

    //        return Json(new
    //        {
    //            total = totalCount,
    //            inactive = inactiveCount,
    //            students
    //        });
    //    }

    //    public async Task<IActionResult> Archive()
    //    {
    //        var entities = await _db.Students
    //                        .IgnoreQueryFilters()
    //                        .Where(s => !s.IsActive)
    //                        .AsNoTracking()
    //                        .Include(s => s.Class)
    //                        .OrderByDescending(s => s.DeletedAt)
    //                        .ToListAsync();

    //        var students = entities.Select(s => new StudentListItemViewModel
    //        {
    //            Id = s.Id,
    //            Photo = s.PhotoPath ?? "/uploads/students/default.png",
    //            FirstName = s.FirstName,
    //            LastName = s.LastName,
    //            NationalCode = s.NationalCode,
    //            Grade = s.Grade,
    //            SchoolName = s.SchoolName,
    //            CoachName = s.CoachName,
    //            IsActive = s.IsActive,
    //            InactiveReason = s.InactiveReason,
    //            ClassId = s.ClassId,
    //            ClassName = s.Class != null ? s.Class.Name : "",
    //            PaymentStatus = s.PaymentStatus,
    //            EntryDateShamsi = PersianDateConverter.ToShamsiString(s.EntryDate),
    //            BirthDateShamsi = PersianDateConverter.ToShamsiString(s.BirthDate)
    //        }).ToList();

    //        return View("Archive", students);
    //    }

    //    public async Task<IActionResult> Details(int id)
    //    {
    //        // =========================================================
    //        // 1. دریافت اطلاعات دانش‌آموز
    //        // شامل دانش‌آموزان فعال و غیرفعال
    //        // =========================================================

    //        var s = await _db.Students
    //            .IgnoreQueryFilters()
    //            .Include(x => x.Class)
    //            .AsNoTracking()
    //            .FirstOrDefaultAsync(x => x.Id == id);

    //        if (s == null)
    //            return NotFound();

    //        // =========================================================
    //        // 2. دریافت تمام دوره‌های شهریه دانش‌آموز
    //        // =========================================================

    //        var tuitionPeriods = await _db.StudentTuitionPeriods
    //            .AsNoTracking()
    //            .Where(x => x.StudentId == s.Id)
    //            .OrderByDescending(x => x.PersianYear)
    //            .ThenByDescending(x => x.HalfYear)
    //            .ToListAsync();

    //        // =========================================================
    //        // 3. دریافت پرداخت‌های متعلق به دوره‌های دانش‌آموز
    //        // =========================================================

    //        var periodIds = tuitionPeriods
    //            .Select(x => x.Id)
    //            .ToList();

    //        var periodPayments = await _db.StudentPayments
    //            .AsNoTracking()
    //            .Where(x =>
    //                x.StudentId == s.Id &&
    //                x.StudentTuitionPeriodId.HasValue &&
    //                periodIds.Contains(x.StudentTuitionPeriodId.Value))
    //            .OrderByDescending(x => x.PaidAt)
    //            .ThenByDescending(x => x.Id)
    //            .ToListAsync();

    //        // =========================================================
    //        // 4. ایجاد ViewModel مربوط به هر دوره مالی
    //        // =========================================================

    //        var periodViewModels = tuitionPeriods
    //            .Select(period =>
    //            {
    //                var paymentsOfPeriod = periodPayments
    //                    .Where(p => p.StudentTuitionPeriodId == period.Id)
    //                    .Select(p => new StudentTuitionPaymentViewModel
    //                    {
    //                        Id = p.Id,
    //                        StudentId = p.StudentId,
    //                        StudentTuitionPeriodId = period.Id,
    //                        Amount = p.Amount,
    //                        PaidAt = p.PaidAt,
    //                        Note = p.Note
    //                    })
    //                    .ToList();

    //                return new StudentTuitionPeriodViewModel
    //                {
    //                    Id = period.Id,
    //                    StudentId = period.StudentId,
    //                    PersianYear = period.PersianYear,
    //                    HalfYear = period.HalfYear,
    //                    ApprovedAmount = period.ApprovedAmount,
    //                    ApprovedAt = period.ApprovedAt,

    //                    TotalPaid = paymentsOfPeriod.Sum(p => p.Amount),

    //                    Payments = paymentsOfPeriod
    //                };
    //            })
    //            .ToList();

    //        // =========================================================
    //        // 5. ایجاد خلاصه مالی تمام دوره‌های دانش‌آموز
    //        // =========================================================

    //        var tuitionSummary = new StudentTuitionSummaryViewModel
    //        {
    //            StudentId = s.Id,
    //            Periods = periodViewModels
    //        };

    //        // =========================================================
    //        // 6. آخرین دوره مصوب دانش‌آموز
    //        //
    //        // توجه:
    //        // آخرین دوره مصوب لزوماً دوره جاری تقویمی نیست.
    //        // =========================================================

    //        var latestPeriod = tuitionSummary.LatestPeriod;

    //        decimal approved = latestPeriod?.ApprovedAmount ?? 0m;
    //        decimal paidSum = latestPeriod?.TotalPaid ?? 0m;
    //        decimal remaining = latestPeriod?.RemainingAmount ?? 0m;

    //        PaymentStatus finalStatus =
    //            latestPeriod?.PaymentStatus ?? PaymentStatus.Unpaid;

    //        decimal? finalPaidAmountSoFar =
    //            paidSum > 0m ? paidSum : null;

    //        // =========================================================
    //        // 7. آماده‌سازی اطلاعات مالی برای Details.cshtml
    //        // =========================================================

    //        ViewBag.TuitionSummary = tuitionSummary;

    //        ViewBag.LatestTuitionPeriod = latestPeriod;

    //        ViewBag.RemainingAmount = remaining;

    //        // حفظ سازگاری با جدول ریزپرداخت‌های فعلی Details
    //        // فقط پرداخت‌های آخرین دوره مصوب نمایش داده می‌شوند.
    //        //
    //        // در مرحله اصلاح View، نمایش تمام دوره‌ها
    //        // و ریزپرداخت‌های مستقل هر دوره اضافه خواهد شد.

    //        ViewBag.Payments = latestPeriod?.Payments;

    //        // =========================================================
    //        // 8. ساخت ViewModel اصلی دانش‌آموز
    //        // تمام اطلاعات غیرمالی مطابق اکشن قبلی حفظ شده‌اند.
    //        // =========================================================

    //        var vm = new StudentListItemViewModel
    //        {
    //            Id = s.Id,

    //            Photo = string.IsNullOrWhiteSpace(s.PhotoPath)
    //                ? "/uploads/students/default.png"
    //                : s.PhotoPath,

    //            FirstName = s.FirstName,
    //            LastName = s.LastName,
    //            NationalCode = s.NationalCode,
    //            Grade = s.Grade,
    //            SchoolName = s.SchoolName,
    //            CoachName = s.CoachName,

    //            IsActive = s.IsActive,
    //            InactiveReason = s.InactiveReason,
    //            IsParentInEitaa = s.IsParentInEitaa,

    //            ClassId = s.ClassId,
    //            ClassName = s.Class?.Name,

    //            ConsentForm = s.ConsentForm,
    //            StudentInterviewForm = s.StudentInterviewForm,
    //            ParentInterviewForm = s.ParentInterviewForm,
    //            TalentTest = s.TalentTest,
    //            PsychologyForm = s.PsychologyForm,
    //            IQTest = s.IQTest,
    //            WarkTest = s.WarkTest,

    //            StudentPhone = s.StudentPhone,
    //            FatherPhone = s.FatherPhone,
    //            MotherPhone = s.MotherPhone,

    //            FatherJob = s.FatherJob,
    //            MotherJob = s.MotherJob,

    //            HomeAddress = s.HomeAddress,

    //            OwnershipStatus = s.OwnershipStatus,

    //            LastAverageScore = s.LastAverageScore,
    //            LastAverageDescription = s.LastAverageDescription,

    //            // =====================================================
    //            // اطلاعات مالی آخرین دوره مصوب
    //            // =====================================================

    //            ApprovedSixMonthTuition =
    //                latestPeriod != null ? approved : null,

    //            PaidAmountSoFar = finalPaidAmountSoFar,

    //            PaymentStatus = finalStatus,

    //            // =====================================================
    //            // تاریخ‌های شمسی
    //            // =====================================================

    //            EntryDateShamsi =
    //                PersianDateConverter.ToShamsiString(s.EntryDate),

    //            BirthDateShamsi =
    //                PersianDateConverter.ToShamsiString(s.BirthDate)
    //        };

    //        return View(vm);
    //    }

    //    [HttpGet]
    //    public IActionResult Create()
    //    {
    //        // =========================================================
    //        // NEW: تعیین سال شمسی و نیم‌سال جاری
    //        // =========================================================

    //        var persianCalendar = new System.Globalization.PersianCalendar();
    //        var today = DateTime.Now;

    //        var currentPersianYear = persianCalendar.GetYear(today);
    //        var currentPersianMonth = persianCalendar.GetMonth(today);

    //        byte currentHalfYear = (byte)(currentPersianMonth <= 6 ? 1 : 2);

    //        var vm = new Data.VModels.StudentCreateViewModel
    //        {
    //            TuitionPersianYear = currentPersianYear,
    //            TuitionHalfYear = currentHalfYear
    //        };

    //        // در صورت نیاز select lists را اینجا لود کن (مثال):
    //        // ViewBag.Classes = new SelectList(_db.Classes.AsNoTracking().ToList(), "Id", "Name");

    //        return View(vm);
    //    }

    //    [HttpPost]
    //    [ValidateAntiForgeryToken]
    //    public async Task<IActionResult> Create(Data.VModels.StudentCreateViewModel model, IFormFile? Photo)
    //    {
    //        // =========================================================
    //        // Helper: Collect ModelState Errors
    //        // =========================================================

    //        string CollectModelErrors()
    //        {
    //            var errors = ModelState
    //                .Where(kvp => kvp.Value?.Errors?.Count > 0)
    //                .SelectMany(kvp => kvp.Value!.Errors.Select(e =>
    //                    $"{kvp.Key}: {e.ErrorMessage}"))
    //                .ToList();

    //            return errors.Count == 0 ? "" : string.Join(" | ", errors);
    //        }

    //        // =========================================================
    //        // 1) Validate Model
    //        // =========================================================

    //        if (!ModelState.IsValid)
    //        {
    //            var details = CollectModelErrors();

    //            TempData["NotifyJson"] = JsonSerializer.Serialize(new
    //            {
    //                type = "error",
    //                message = string.IsNullOrWhiteSpace(details)
    //                    ? "اطلاعات وارد شده معتبر نیست. لطفاً کلیه مقادیر را بررسی کنید."
    //                    : $"فرم نامعتبر است: {details}"
    //            });

    //            ViewBag.Classes = new SelectList(
    //                await _db.Classes.AsNoTracking().ToListAsync(),
    //                "Id",
    //                "Name"
    //            );

    //            return View(model);
    //        }

    //        // =========================================================
    //        // 2) Duplicate NationalCode Check
    //        // =========================================================

    //        var nationalCode = (model.NationalCode ?? "").Trim();

    //        if (!string.IsNullOrWhiteSpace(nationalCode))
    //        {
    //            var existingStudent = await _db.Students
    //                .IgnoreQueryFilters()
    //                .AsNoTracking()
    //                .AnyAsync(s => s.NationalCode == nationalCode);

    //            if (existingStudent)
    //            {
    //                TempData["NotifyJson"] = JsonSerializer.Serialize(new
    //                {
    //                    type = "error",
    //                    message = "کد ملی وارد شده قبلاً ثبت شده است. لطفاً کد ملی صحیح وارد کنید."
    //                });

    //                ViewBag.Classes = new SelectList(
    //                    await _db.Classes.AsNoTracking().ToListAsync(),
    //                    "Id",
    //                    "Name"
    //                );

    //                return View(model);
    //            }
    //        }

    //        // =========================================================
    //        // 3) Parse Shamsi Dates
    //        // =========================================================

    //        DateTime? birthDate = null;
    //        DateTime? entryDate = null;

    //        if (!string.IsNullOrWhiteSpace(model.BirthDateShamsi))
    //        {
    //            if (!PersianDateConverter.TryParseShamsiToDate(
    //                    model.BirthDateShamsi.Trim(),
    //                    out var bd))
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.BirthDateShamsi),
    //                    "فرمت تاریخ تولد نامعتبر است"
    //                );
    //            }
    //            else
    //            {
    //                birthDate = bd;
    //            }
    //        }

    //        if (!string.IsNullOrWhiteSpace(model.EntryDateShamsi))
    //        {
    //            if (!PersianDateConverter.TryParseShamsiToDate(
    //                    model.EntryDateShamsi.Trim(),
    //                    out var ed))
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.EntryDateShamsi),
    //                    "فرمت تاریخ ورود نامعتبر است"
    //                );
    //            }
    //            else
    //            {
    //                entryDate = ed;
    //            }
    //        }

    //        if (!ModelState.IsValid)
    //        {
    //            var details = CollectModelErrors();

    //            TempData["NotifyJson"] = JsonSerializer.Serialize(new
    //            {
    //                type = "error",
    //                message = string.IsNullOrWhiteSpace(details)
    //                    ? "فرم شامل خطا است."
    //                    : $"فرم شامل خطا است: {details}"
    //            });

    //            ViewBag.Classes = new SelectList(
    //                await _db.Classes.AsNoTracking().ToListAsync(),
    //                "Id",
    //                "Name"
    //            );

    //            return View(model);
    //        }

    //        // =========================================================
    //        // 4) Validate Tuition / Payment Rules
    //        // =========================================================

    //        var approved = model.ApprovedSixMonthTuition ?? 0m;
    //        var initialPayment = model.InitialPaymentAmount ?? 0m;

    //        var hasTuitionYear = model.TuitionPersianYear.HasValue;
    //        var hasTuitionHalfYear = model.TuitionHalfYear.HasValue;

    //        // انتخاب کامل دوره مالی
    //        var hasCompleteTuitionPeriod =
    //            hasTuitionYear && hasTuitionHalfYear;

    //        // آیا کاربر مبلغ شهریه یا پرداخت اولیه وارد کرده است؟
    //        var hasFinancialAmount =
    //            model.ApprovedSixMonthTuition.HasValue ||
    //            model.InitialPaymentAmount.HasValue;

    //        // آیا باید مصوبه دوره ثبت شود؟
    //        var shouldCreateTuitionPeriod =
    //            hasCompleteTuitionPeriod &&
    //            model.ApprovedSixMonthTuition.HasValue;

    //        // ---------------------------------------------------------
    //        // Validate Amounts
    //        // ---------------------------------------------------------

    //        if (approved < 0)
    //        {
    //            ModelState.AddModelError(
    //                nameof(model.ApprovedSixMonthTuition),
    //                "مبلغ شهریه نمی‌تواند منفی باشد."
    //            );
    //        }

    //        if (initialPayment < 0)
    //        {
    //            ModelState.AddModelError(
    //                nameof(model.InitialPaymentAmount),
    //                "مبلغ پرداخت اولیه نمی‌تواند منفی باشد."
    //            );
    //        }

    //        // ---------------------------------------------------------
    //        // Validate Tuition Period
    //        // ---------------------------------------------------------

    //        if (hasFinancialAmount && !hasTuitionYear)
    //        {
    //            ModelState.AddModelError(
    //                nameof(model.TuitionPersianYear),
    //                "برای ثبت شهریه یا پرداخت اولیه، انتخاب سال شمسی الزامی است."
    //            );
    //        }

    //        if (hasFinancialAmount && !hasTuitionHalfYear)
    //        {
    //            ModelState.AddModelError(
    //                nameof(model.TuitionHalfYear),
    //                "برای ثبت شهریه یا پرداخت اولیه، انتخاب دوره شش‌ماهه الزامی است."
    //            );
    //        }

    //        if (hasTuitionYear && !hasTuitionHalfYear)
    //        {
    //            ModelState.AddModelError(
    //                nameof(model.TuitionHalfYear),
    //                "لطفاً دوره شش‌ماهه شهریه را مشخص کنید."
    //            );
    //        }

    //        if (!hasTuitionYear && hasTuitionHalfYear)
    //        {
    //            ModelState.AddModelError(
    //                nameof(model.TuitionPersianYear),
    //                "لطفاً سال شمسی شهریه را مشخص کنید."
    //            );
    //        }

    //        if (hasTuitionYear &&
    //            (model.TuitionPersianYear!.Value < 1300 ||
    //             model.TuitionPersianYear.Value > 1500))
    //        {
    //            ModelState.AddModelError(
    //                nameof(model.TuitionPersianYear),
    //                "سال شمسی شهریه معتبر نیست."
    //            );
    //        }

    //        if (hasTuitionHalfYear &&
    //            model.TuitionHalfYear!.Value != 1 &&
    //            model.TuitionHalfYear.Value != 2)
    //        {
    //            ModelState.AddModelError(
    //                nameof(model.TuitionHalfYear),
    //                "دوره شش‌ماهه باید اول یا دوم باشد."
    //            );
    //        }

    //        // ---------------------------------------------------------
    //        // Validate Initial Payment
    //        // ---------------------------------------------------------

    //        if (initialPayment > 0 && approved <= 0)
    //        {
    //            ModelState.AddModelError(
    //                nameof(model.InitialPaymentAmount),
    //                "برای ثبت پرداخت اولیه، ابتدا باید شهریه مصوب مثبت ثبت شود."
    //            );
    //        }

    //        if (approved > 0 && initialPayment > approved)
    //        {
    //            ModelState.AddModelError(
    //                nameof(model.InitialPaymentAmount),
    //                "مبلغ پرداخت اولیه نمی‌تواند بیشتر از شهریه مصوب باشد."
    //            );
    //        }

    //        // ---------------------------------------------------------
    //        // Validate Tuition Period Without Approved Amount
    //        // ---------------------------------------------------------

    //        if (hasCompleteTuitionPeriod &&
    //            !model.ApprovedSixMonthTuition.HasValue &&
    //            initialPayment > 0)
    //        {
    //            ModelState.AddModelError(
    //                nameof(model.ApprovedSixMonthTuition),
    //                "برای ثبت پرداخت اولیه، مبلغ شهریه مصوب را وارد کنید."
    //            );
    //        }

    //        // ---------------------------------------------------------
    //        // Return Validation Errors
    //        // ---------------------------------------------------------

    //        if (!ModelState.IsValid)
    //        {
    //            var details = CollectModelErrors();

    //            TempData["NotifyJson"] = JsonSerializer.Serialize(new
    //            {
    //                type = "error",
    //                message = string.IsNullOrWhiteSpace(details)
    //                    ? "فرم شامل خطا است."
    //                    : $"فرم شامل خطا است: {details}"
    //            });

    //            ViewBag.Classes = new SelectList(
    //                await _db.Classes.AsNoTracking().ToListAsync(),
    //                "Id",
    //                "Name"
    //            );

    //            return View(model);
    //        }

    //        // =========================================================
    //        // 5) Photo Upload
    //        // =========================================================

    //        string photoPath = "/uploads/students/default.png";

    //        if (Photo != null && Photo.Length > 0)
    //        {
    //            var ext = Path.GetExtension(Photo.FileName).ToLowerInvariant();

    //            var allowedExt = new[]
    //            {
    //        ".jpg",
    //        ".jpeg",
    //        ".png",
    //        ".webp"
    //    };

    //            if (!allowedExt.Contains(ext))
    //            {
    //                TempData["NotifyJson"] = JsonSerializer.Serialize(new
    //                {
    //                    type = "error",
    //                    message = "فرمت تصویر مجاز نیست."
    //                });

    //                ViewBag.Classes = new SelectList(
    //                    await _db.Classes.AsNoTracking().ToListAsync(),
    //                    "Id",
    //                    "Name"
    //                );

    //                return View(model);
    //            }

    //            var uploads = Path.Combine(
    //                _env.WebRootPath!,
    //                "uploads",
    //                "students"
    //            );

    //            Directory.CreateDirectory(uploads);

    //            var fileName = $"{Guid.NewGuid()}{ext}";
    //            var filePath = Path.Combine(uploads, fileName);

    //            await using var fs = new FileStream(
    //                filePath,
    //                FileMode.Create
    //            );

    //            await Photo.CopyToAsync(fs);

    //            photoPath = $"/uploads/students/{fileName}";
    //        }

    //        // =========================================================
    //        // 6) Create Student + Tuition Period + Initial Payment
    //        //    All Operations In One Transaction
    //        // =========================================================

    //        await using var tx = await _db.Database.BeginTransactionAsync();

    //        try
    //        {
    //            // =====================================================
    //            // 6-1) Create Student
    //            // =====================================================

    //            var student = new Student
    //            {
    //                FirstName = model.FirstName,
    //                LastName = model.LastName,
    //                FatherName = model.FatherName,
    //                SchoolName = model.SchoolName,
    //                Grade = model.Grade,
    //                CoachName = model.CoachName,
    //                NationalCode = nationalCode,

    //                BirthDate = birthDate,
    //                EntryDate = entryDate,
    //                PhotoPath = photoPath,

    //                HomeAddress = model.HomeAddress,
    //                OwnershipStatus =
    //                    model.OwnershipStatus ?? OwnershipStatus.Owner,

    //                StudentPhone = model.StudentPhone,
    //                FatherPhone = model.FatherPhone,
    //                MotherPhone = model.MotherPhone,
    //                IsParentInEitaa = model.IsParentInEitaa,

    //                FatherJob = model.FatherJob,
    //                MotherJob = model.MotherJob,

    //                LastAverageScore = model.LastAverageScore,
    //                LastAverageDescription = model.LastAverageDescription,

    //                // =================================================
    //                // LEGACY FIELD:
    //                // برای سازگاری موقت با بخش‌های قدیمی پروژه
    //                // منبع اصلی شهریه StudentTuitionPeriods است.
    //                // =================================================

    //                ApprovedSixMonthTuition =
    //                    shouldCreateTuitionPeriod
    //                        ? model.ApprovedSixMonthTuition
    //                        : null,

    //                // =================================================
    //                // END LEGACY FIELD
    //                // =================================================

    //                WorkgroupName = model.WorkgroupName,

    //                ConsentForm = model.ConsentForm,
    //                StudentInterviewForm = model.StudentInterviewForm,
    //                ParentInterviewForm = model.ParentInterviewForm,
    //                TalentTest = model.TalentTest,
    //                PsychologyForm = model.PsychologyForm,
    //                IQTest = model.IQTest,
    //                WarkTest = model.WarkTest,

    //                ClassId = model.ClassId,
    //                IsActive = model.IsActive
    //            };

    //            _db.Students.Add(student);

    //            await _db.SaveChangesAsync();

    //            // =====================================================
    //            // 6-2) Create Student Tuition Period
    //            // =====================================================

    //            StudentTuitionPeriod? tuitionPeriod = null;

    //            if (shouldCreateTuitionPeriod)
    //            {
    //                tuitionPeriod = new StudentTuitionPeriod
    //                {
    //                    StudentId = student.Id,

    //                    PersianYear =
    //                        model.TuitionPersianYear!.Value,

    //                    HalfYear =
    //                        model.TuitionHalfYear!.Value,

    //                    ApprovedAmount = approved,

    //                    ApprovedAt = DateTime.Now
    //                };

    //                _db.Set<StudentTuitionPeriod>().Add(tuitionPeriod);

    //                await _db.SaveChangesAsync();
    //            }

    //            // =====================================================
    //            // 6-3) Create Initial Payment
    //            // =====================================================

    //            if (initialPayment > 0)
    //            {
    //                // طبق اعتبارسنجی‌های قبلی، در این حالت
    //                // حتماً یک مصوبه معتبر ایجاد شده است.

    //                if (tuitionPeriod == null)
    //                {
    //                    throw new InvalidOperationException(
    //                        "برای ثبت پرداخت اولیه، دوره شهریه معتبر یافت نشد."
    //                    );
    //                }

    //                var payment = new StudentPayment
    //                {
    //                    StudentId = student.Id,

    //                    // NEW: ارتباط مستقیم پرداخت با دوره شهریه
    //                    StudentTuitionPeriodId = tuitionPeriod.Id,

    //                    Amount = initialPayment,

    //                    PaidAt = DateTime.Now,

    //                    Note = "پرداخت اولیه هنگام ثبت دانش‌آموز"
    //                };

    //                _db.Set<StudentPayment>().Add(payment);

    //                await _db.SaveChangesAsync();
    //            }

    //            // =====================================================
    //            // 6-4) Commit Transaction
    //            // =====================================================

    //            await tx.CommitAsync();

    //            TempData["NotifyJson"] = JsonSerializer.Serialize(new
    //            {
    //                type = "success",
    //                message = "اطلاعات دانش‌آموز جدید با موفقیت ثبت شد."
    //            });

    //            return RedirectToAction(nameof(Index));
    //        }
    //        catch (Exception ex)
    //        {
    //            await tx.RollbackAsync();

    //            // =====================================================
    //            // Error Details
    //            // =====================================================

    //            var msg = ex.Message;

    //            if (ex.InnerException != null)
    //            {
    //                msg += " | INNER: " + ex.InnerException.Message;
    //            }

    //            TempData["NotifyJson"] = JsonSerializer.Serialize(new
    //            {
    //                type = "error",
    //                message = "خطا در ثبت اطلاعات: " + msg
    //            });

    //            ViewBag.Classes = new SelectList(
    //                await _db.Classes.AsNoTracking().ToListAsync(),
    //                "Id",
    //                "Name"
    //            );

    //            return View(model);
    //        }
    //    }

    //    [HttpGet]
    //    public async Task<IActionResult> Edit(int id, int? tuitionPeriodId = null)
    //    {
    //        // =====================================================
    //        // 1) دریافت اطلاعات دانش‌آموز
    //        // =====================================================

    //        var s = await _db.Students
    //            .IgnoreQueryFilters()
    //            .Include(x => x.Class)
    //            .AsNoTracking()
    //            .FirstOrDefaultAsync(x => x.Id == id);

    //        if (s == null)
    //        {
    //            TempData["ErrorMessage"] = "دانش‌آموز مورد نظر یافت نشد.";
    //            return RedirectToAction(nameof(Index));
    //        }

    //        // =====================================================
    //        // 2) دریافت تمام دوره‌های شهریه دانش‌آموز
    //        // =====================================================

    //        var tuitionPeriodEntities = await _db.Set<StudentTuitionPeriod>()
    //            .AsNoTracking()
    //            .Where(p => p.StudentId == id)
    //            .OrderByDescending(p => p.PersianYear)
    //            .ThenByDescending(p => p.HalfYear)
    //            .ToListAsync();

    //        // =====================================================
    //        // 3) دریافت پرداخت‌های متعلق به دوره‌ها
    //        // =====================================================

    //        var periodIds = tuitionPeriodEntities
    //            .Select(p => p.Id)
    //            .ToList();

    //        var paymentEntities = periodIds.Count == 0
    //            ? new List<StudentPayment>()
    //            : await _db.Set<StudentPayment>()
    //                .AsNoTracking()
    //                .Where(p =>
    //                    p.StudentId == id &&
    //                    p.StudentTuitionPeriodId.HasValue &&
    //                    periodIds.Contains(p.StudentTuitionPeriodId.Value))
    //                .OrderByDescending(p => p.PaidAt)
    //                .ThenByDescending(p => p.Id)
    //                .ToListAsync();

    //        // =====================================================
    //        // 4) تبدیل اطلاعات به ViewModel دوره‌ها
    //        // =====================================================

    //        var tuitionPeriods = tuitionPeriodEntities
    //            .Select(period =>
    //            {
    //                var payments = paymentEntities
    //                    .Where(p => p.StudentTuitionPeriodId == period.Id)
    //                    .Select(p => new StudentTuitionPaymentViewModel
    //                    {
    //                        Id = p.Id,
    //                        StudentId = p.StudentId,
    //                        StudentTuitionPeriodId = period.Id,
    //                        Amount = p.Amount,
    //                        PaidAt = p.PaidAt,
    //                        Note = p.Note
    //                    })
    //                    .ToList();

    //                return new StudentTuitionPeriodViewModel
    //                {
    //                    Id = period.Id,
    //                    StudentId = period.StudentId,
    //                    PersianYear = period.PersianYear,
    //                    HalfYear = period.HalfYear,
    //                    ApprovedAmount = period.ApprovedAmount,
    //                    ApprovedAt = period.ApprovedAt,
    //                    TotalPaid = payments.Sum(p => p.Amount),
    //                    Payments = payments
    //                };
    //            })
    //            .ToList();

    //        // =====================================================
    //        // 5) انتخاب دوره شهریه
    //        // =====================================================

    //        StudentTuitionPeriodViewModel? selectedPeriod = null;

    //        if (tuitionPeriodId.HasValue)
    //        {
    //            selectedPeriod = tuitionPeriods
    //                .FirstOrDefault(p => p.Id == tuitionPeriodId.Value);

    //            if (selectedPeriod == null)
    //            {
    //                TempData["ErrorMessage"] =
    //                    "دوره شهریه انتخاب‌شده برای این دانش‌آموز معتبر نیست.";

    //                return RedirectToAction(nameof(Edit), new { id });
    //            }
    //        }
    //        else
    //        {
    //            selectedPeriod = tuitionPeriods.FirstOrDefault();
    //        }

    //        // =====================================================
    //        // 6) محاسبه وضعیت پرداخت دوره انتخاب‌شده
    //        // =====================================================

    //        var approved = selectedPeriod?.ApprovedAmount ?? 0m;
    //        var paidSum = selectedPeriod?.TotalPaid ?? 0m;

    //        var status =
    //            approved <= 0m ? PaymentStatus.Unpaid :
    //            paidSum <= 0m ? PaymentStatus.Unpaid :
    //            paidSum >= approved ? PaymentStatus.Paid :
    //            PaymentStatus.InProgress;

    //        // =====================================================
    //        // 7) تبدیل تاریخ تولد به اجزای شمسی
    //        // =====================================================

    //        (int? by, int? bm, int? bd) = (null, null, null);

    //        if (s.BirthDate.HasValue)
    //        {
    //            var sh = PersianDateConverter.ToShamsiString(s.BirthDate);

    //            if (!string.IsNullOrWhiteSpace(sh))
    //            {
    //                var parts = sh.Split('/');

    //                if (parts.Length >= 3 &&
    //                    int.TryParse(parts[0], out var _by) &&
    //                    int.TryParse(parts[1], out var _bm) &&
    //                    int.TryParse(parts[2], out var _bd))
    //                {
    //                    (by, bm, bd) = (_by, _bm, _bd);
    //                }
    //            }
    //        }

    //        // =====================================================
    //        // 8) تبدیل تاریخ ورود به اجزای شمسی
    //        // =====================================================

    //        (int? ey, int? em, int? ed) = (null, null, null);

    //        if (s.EntryDate.HasValue)
    //        {
    //            var sh = PersianDateConverter.ToShamsiString(s.EntryDate);

    //            if (!string.IsNullOrWhiteSpace(sh))
    //            {
    //                var parts = sh.Split('/');

    //                if (parts.Length >= 3 &&
    //                    int.TryParse(parts[0], out var _ey) &&
    //                    int.TryParse(parts[1], out var _em) &&
    //                    int.TryParse(parts[2], out var _ed))
    //                {
    //                    (ey, em, ed) = (_ey, _em, _ed);
    //                }
    //            }
    //        }

    //        // =====================================================
    //        // 9) تکمیل StudentEditViewModel
    //        // =====================================================

    //        var vm = new StudentEditViewModel
    //        {
    //            Id = s.Id,

    //            FirstName = s.FirstName,
    //            LastName = s.LastName,
    //            FatherName = s.FatherName,
    //            SchoolName = s.SchoolName,
    //            Grade = s.Grade,
    //            CoachName = s.CoachName,
    //            NationalCode = s.NationalCode,

    //            ClassId = s.ClassId,
    //            PhotoPath = s.PhotoPath,
    //            InactiveReason = s.InactiveReason,
    //            WorkgroupName = s.WorkgroupName,

    //            ConsentForm = s.ConsentForm,
    //            StudentInterviewForm = s.StudentInterviewForm,
    //            ParentInterviewForm = s.ParentInterviewForm,
    //            TalentTest = s.TalentTest,
    //            PsychologyForm = s.PsychologyForm,
    //            IQTest = s.IQTest,
    //            WarkTest = s.WarkTest,

    //            IsActive = s.IsActive,

    //            HomeAddress = s.HomeAddress,
    //            StudentPhone = s.StudentPhone,
    //            FatherJob = s.FatherJob,
    //            MotherJob = s.MotherJob,
    //            FatherPhone = s.FatherPhone,
    //            MotherPhone = s.MotherPhone,
    //            OwnershipStatus = s.OwnershipStatus,

    //            LastAverageScore = s.LastAverageScore,
    //            LastAverageDescription = s.LastAverageDescription,

    //            IsParentInEitaa = s.IsParentInEitaa,

    //            RowVersion = s.RowVersion != null
    //                ? Convert.ToBase64String(s.RowVersion)
    //                : null,

    //            // ================================================
    //            // NEW: اطلاعات مالی دوره انتخاب‌شده
    //            // ================================================

    //            SelectedTuitionPeriodId = selectedPeriod?.Id,

    //            TuitionPersianYear = selectedPeriod?.PersianYear,

    //            TuitionHalfYear = selectedPeriod?.HalfYear,

    //            TuitionPeriods = tuitionPeriods,

    //            ApprovedSixMonthTuition = selectedPeriod?.ApprovedAmount,

    //            PaidAmountSoFar = paidSum,

    //            PaymentStatus = status,

    //            // ================================================
    //            // تاریخ‌های شمسی
    //            // ================================================

    //            BirthYear = by,
    //            BirthMonth = bm,
    //            BirthDay = bd,

    //            EntryYear = ey,
    //            EntryMonth = em,
    //            EntryDay = ed,

    //            BirthDateShamsi = s.BirthDate.HasValue
    //                ? PersianDateConverter.ToShamsiString(s.BirthDate)
    //                : null,

    //            EntryDateShamsi = s.EntryDate.HasValue
    //                ? PersianDateConverter.ToShamsiString(s.EntryDate)
    //                : null
    //        };

    //        // =====================================================
    //        // 10) NEW: دریافت پرداخت‌های قدیمی فاقد دوره شهریه
    //        // =====================================================

    //        // این پرداخت‌ها در StudentPayments وجود دارند،
    //        // اما به هیچ StudentTuitionPeriod متصل نیستند.
    //        //
    //        // این بخش صرفاً برای نمایش و مدیریت سوابق قدیمی است.
    //        // مبالغ آن‌ها نباید به پرداخت‌های دوره انتخاب‌شده اضافه شوند.

    //        vm.LegacyPayments = await _db.StudentPayments
    //            .AsNoTracking()
    //            .Where(p =>
    //                p.StudentId == id &&
    //                p.StudentTuitionPeriodId == null)
    //            .OrderByDescending(p => p.PaidAt)
    //            .ThenByDescending(p => p.Id)
    //            .Select(p => new StudentLegacyPaymentViewModel
    //            {
    //                Id = p.Id,
    //                StudentId = p.StudentId,
    //                Amount = p.Amount,
    //                PaidAt = p.PaidAt,
    //                Note = p.Note
    //            })
    //            .ToListAsync();

    //        // =====================================================
    //        // 11) اطلاعات کلاس‌ها
    //        // =====================================================

    //        ViewBag.Classes = new SelectList(
    //            await _db.Classes.AsNoTracking().ToListAsync(),
    //            "Id",
    //            "Name"
    //        );

    //        // =====================================================
    //        // 12) نمایش صفحه ویرایش
    //        // =====================================================

    //        return View("Edit", vm);
    //    }

    //    // =========================================================
    //    // POST: Students/Edit
    //    // ویرایش دانش‌آموز + مدیریت مستقل دوره‌های شهریه
    //    // =========================================================

    //    [HttpPost]
    //    [ValidateAntiForgeryToken]
    //    public async Task<IActionResult> Edit(StudentEditViewModel model)
    //    {
    //        // =====================================================
    //        // Helper: بارگذاری مجدد اطلاعات موردنیاز View
    //        // =====================================================

    //        async Task<IActionResult> ReturnWithModelAsync(string errorMessage = "")
    //        {
    //            if (!string.IsNullOrWhiteSpace(errorMessage))
    //            {
    //                TempData["ErrorMessage"] = errorMessage;
    //            }

    //            var periods = await _db.Set<StudentTuitionPeriod>()
    //                .AsNoTracking()
    //                .Where(p => p.StudentId == model.Id)
    //                .OrderByDescending(p => p.PersianYear)
    //                .ThenByDescending(p => p.HalfYear)
    //                .ToListAsync();

    //            var periodIds = periods
    //                .Select(p => p.Id)
    //                .ToList();

    //            var payments = periodIds.Count == 0
    //                ? new List<StudentPayment>()
    //                : await _db.Set<StudentPayment>()
    //                    .AsNoTracking()
    //                    .Where(p =>
    //                        p.StudentId == model.Id &&
    //                        p.StudentTuitionPeriodId.HasValue &&
    //                        periodIds.Contains(p.StudentTuitionPeriodId.Value))
    //                    .ToListAsync();

    //            model.TuitionPeriods = periods
    //                .Select(period =>
    //                {
    //                    var periodPayments = payments
    //                        .Where(p => p.StudentTuitionPeriodId == period.Id)
    //                        .Select(p => new StudentTuitionPaymentViewModel
    //                        {
    //                            Id = p.Id,
    //                            StudentId = p.StudentId,
    //                            StudentTuitionPeriodId = period.Id,
    //                            Amount = p.Amount,
    //                            PaidAt = p.PaidAt,
    //                            Note = p.Note
    //                        })
    //                        .ToList();

    //                    return new StudentTuitionPeriodViewModel
    //                    {
    //                        Id = period.Id,
    //                        StudentId = period.StudentId,
    //                        PersianYear = period.PersianYear,
    //                        HalfYear = period.HalfYear,
    //                        ApprovedAmount = period.ApprovedAmount,
    //                        ApprovedAt = period.ApprovedAt,
    //                        TotalPaid = periodPayments.Sum(p => p.Amount),
    //                        Payments = periodPayments
    //                    };
    //                })
    //                .ToList();

    //            var selectedPeriod = model.TuitionPeriods
    //                .FirstOrDefault(p => p.Id == model.SelectedTuitionPeriodId);

    //            // اگر کاربر در حال ایجاد دوره جدید باشد،
    //            // مبالغ واردشده نباید بازنویسی شوند.
    //            if (selectedPeriod != null)
    //            {
    //                model.PaidAmountSoFar = selectedPeriod.TotalPaid;
    //            }
    //            else
    //            {
    //                model.PaidAmountSoFar = 0m;
    //            }

    //            var approved = model.ApprovedSixMonthTuition ?? 0m;
    //            var paidSum = model.PaidAmountSoFar ?? 0m;

    //            model.PaymentStatus =
    //                approved <= 0m ? PaymentStatus.Unpaid :
    //                paidSum <= 0m ? PaymentStatus.Unpaid :
    //                paidSum >= approved ? PaymentStatus.Paid :
    //                PaymentStatus.InProgress;

    //            var student = await _db.Students
    //                .IgnoreQueryFilters()
    //                .AsNoTracking()
    //                .FirstOrDefaultAsync(s => s.Id == model.Id);

    //            if (student != null)
    //            {
    //                model.PhotoPath = student.PhotoPath;
    //            }

    //            ViewBag.Classes = new SelectList(
    //                await _db.Classes.AsNoTracking().ToListAsync(),
    //                "Id",
    //                "Name"
    //            );

    //            return View("Edit", model);
    //        }

    //        // =====================================================
    //        // 1) اعتبارسنجی اولیه
    //        // =====================================================

    //        if (!ModelState.IsValid)
    //        {
    //            return await ReturnWithModelAsync(
    //                "فرم معتبر نیست. لطفاً مقادیر را بررسی کنید."
    //            );
    //        }

    //        // =====================================================
    //        // 2) دریافت دانش‌آموز
    //        // =====================================================

    //        var item = await _db.Students
    //            .IgnoreQueryFilters()
    //            .FirstOrDefaultAsync(s => s.Id == model.Id);

    //        if (item == null)
    //        {
    //            TempData["ErrorMessage"] = "دانش‌آموز یافت نشد.";
    //            return RedirectToAction(nameof(Index));
    //        }

    //        // =====================================================
    //        // 3) کنترل هم‌زمانی
    //        // =====================================================

    //        if (!string.IsNullOrWhiteSpace(model.RowVersion))
    //        {
    //            try
    //            {
    //                var original = Convert.FromBase64String(model.RowVersion);

    //                _db.Entry(item)
    //                    .Property("RowVersion")
    //                    .OriginalValue = original;
    //            }
    //            catch (FormatException)
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.RowVersion),
    //                    "اطلاعات کنترل هم‌زمانی نامعتبر است."
    //                );

    //                return await ReturnWithModelAsync();
    //            }
    //        }

    //        // =====================================================
    //        // 4) اعتبارسنجی تاریخ‌های شمسی
    //        // =====================================================

    //        DateTime? birthDate = null;
    //        DateTime? entryDate = null;

    //        if (!string.IsNullOrWhiteSpace(model.BirthDateShamsi))
    //        {
    //            if (!PersianDateConverter.TryParseShamsiToDate(
    //                    model.BirthDateShamsi.Trim(),
    //                    out var bd))
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.BirthDateShamsi),
    //                    "تاریخ تولد نامعتبر است."
    //                );

    //                return await ReturnWithModelAsync();
    //            }

    //            birthDate = bd;
    //        }
    //        else if (
    //            model.BirthYear.HasValue ||
    //            model.BirthMonth.HasValue ||
    //            model.BirthDay.HasValue)
    //        {
    //            var sh =
    //                $"{model.BirthYear}/{model.BirthMonth}/{model.BirthDay}";

    //            if (!PersianDateConverter.TryParseShamsiToDate(sh, out var bd))
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.BirthDateShamsi),
    //                    "تاریخ تولد نامعتبر است."
    //                );

    //                return await ReturnWithModelAsync();
    //            }

    //            birthDate = bd;
    //        }

    //        if (!string.IsNullOrWhiteSpace(model.EntryDateShamsi))
    //        {
    //            if (!PersianDateConverter.TryParseShamsiToDate(
    //                    model.EntryDateShamsi.Trim(),
    //                    out var ed))
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.EntryDateShamsi),
    //                    "تاریخ ورود نامعتبر است."
    //                );

    //                return await ReturnWithModelAsync();
    //            }

    //            entryDate = ed;
    //        }
    //        else if (
    //            model.EntryYear.HasValue ||
    //            model.EntryMonth.HasValue ||
    //            model.EntryDay.HasValue)
    //        {
    //            var sh =
    //                $"{model.EntryYear}/{model.EntryMonth}/{model.EntryDay}";

    //            if (!PersianDateConverter.TryParseShamsiToDate(sh, out var ed))
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.EntryDateShamsi),
    //                    "تاریخ ورود نامعتبر است."
    //                );

    //                return await ReturnWithModelAsync();
    //            }

    //            entryDate = ed;
    //        }

    //        // =====================================================
    //        // 5) اعتبارسنجی کد ملی
    //        // =====================================================

    //        var nationalCode = (model.NationalCode ?? "").Trim();

    //        if (model.IsActive &&
    //            !string.IsNullOrWhiteSpace(nationalCode))
    //        {
    //            var existsActiveSame = await _db.Students
    //                .IgnoreQueryFilters()
    //                .AsNoTracking()
    //                .AnyAsync(x =>
    //                    x.Id != item.Id &&
    //                    x.IsActive &&
    //                    x.NationalCode == nationalCode);

    //            if (existsActiveSame)
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.NationalCode),
    //                    "کد ملی وارد شده برای یک دانش‌آموز فعال دیگر ثبت شده است."
    //                );

    //                return await ReturnWithModelAsync();
    //            }
    //        }

    //        // =====================================================
    //        // 6) اعتبارسنجی شهریه و پرداخت جدید
    //        // =====================================================

    //        var approved = model.ApprovedSixMonthTuition ?? 0m;
    //        var newPayment = model.NewPaymentAmount ?? 0m;

    //        if (approved < 0m)
    //        {
    //            ModelState.AddModelError(
    //                nameof(model.ApprovedSixMonthTuition),
    //                "شهریه مصوب نمی‌تواند منفی باشد."
    //            );
    //        }

    //        if (newPayment < 0m)
    //        {
    //            ModelState.AddModelError(
    //                nameof(model.NewPaymentAmount),
    //                "مبلغ پرداخت جدید نمی‌تواند منفی باشد."
    //            );
    //        }

    //        // =====================================================
    //        // 7) شناسایی دوره انتخاب‌شده
    //        // =====================================================

    //        StudentTuitionPeriod? selectedPeriodEntity = null;

    //        if (model.SelectedTuitionPeriodId.HasValue)
    //        {
    //            selectedPeriodEntity = await _db.Set<StudentTuitionPeriod>()
    //                .FirstOrDefaultAsync(p =>
    //                    p.Id == model.SelectedTuitionPeriodId.Value &&
    //                    p.StudentId == item.Id);

    //            if (selectedPeriodEntity == null)
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.SelectedTuitionPeriodId),
    //                    "دوره شهریه انتخاب‌شده معتبر نیست."
    //                );
    //            }
    //        }

    //        // =====================================================
    //        // 8) بررسی ایجاد دوره جدید
    //        // =====================================================

    //        var hasYear = model.TuitionPersianYear.HasValue;
    //        var hasHalfYear = model.TuitionHalfYear.HasValue;

    //        var hasFinancialInput =
    //            model.ApprovedSixMonthTuition.HasValue ||
    //            newPayment > 0m;

    //        var shouldCreateNewPeriod =
    //            !model.SelectedTuitionPeriodId.HasValue &&
    //            hasYear &&
    //            hasHalfYear &&
    //            model.ApprovedSixMonthTuition.HasValue;

    //        if (!model.SelectedTuitionPeriodId.HasValue)
    //        {
    //            if (hasFinancialInput && !hasYear)
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.TuitionPersianYear),
    //                    "برای ثبت مصوبه، انتخاب سال شمسی الزامی است."
    //                );
    //            }

    //            if (hasFinancialInput && !hasHalfYear)
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.TuitionHalfYear),
    //                    "برای ثبت مصوبه، انتخاب نیم‌سال الزامی است."
    //                );
    //            }

    //            if (hasYear && !hasHalfYear)
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.TuitionHalfYear),
    //                    "لطفاً دوره شش‌ماهه را انتخاب کنید."
    //                );
    //            }

    //            if (!hasYear && hasHalfYear)
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.TuitionPersianYear),
    //                    "لطفاً سال شمسی را مشخص کنید."
    //                );
    //            }
    //        }

    //        // =====================================================
    //        // 9) کنترل دوره تکراری
    //        // =====================================================

    //        if (shouldCreateNewPeriod)
    //        {
    //            var existsSamePeriod = await _db.Set<StudentTuitionPeriod>()
    //                .AsNoTracking()
    //                .AnyAsync(p =>
    //                    p.StudentId == item.Id &&
    //                    p.PersianYear == model.TuitionPersianYear!.Value &&
    //                    p.HalfYear == model.TuitionHalfYear!.Value);

    //            if (existsSamePeriod)
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.TuitionHalfYear),
    //                    "برای این دانش‌آموز، مصوبه شهریه این سال و نیم‌سال قبلاً ثبت شده است."
    //                );
    //            }
    //        }

    //        // =====================================================
    //        // 10) کنترل هویت دوره موجود
    //        // =====================================================

    //        if (selectedPeriodEntity != null)
    //        {
    //            if (model.TuitionPersianYear.HasValue &&
    //                model.TuitionPersianYear.Value !=
    //                selectedPeriodEntity.PersianYear)
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.TuitionPersianYear),
    //                    "سال شمسی دوره موجود قابل تغییر نیست. برای سال جدید، مصوبه جدید ایجاد کنید."
    //                );
    //            }

    //            if (model.TuitionHalfYear.HasValue &&
    //                model.TuitionHalfYear.Value !=
    //                selectedPeriodEntity.HalfYear)
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.TuitionHalfYear),
    //                    "نیم‌سال دوره موجود قابل تغییر نیست. برای نیم‌سال جدید، مصوبه جدید ایجاد کنید."
    //                );
    //            }
    //        }

    //        // =====================================================
    //        // 11) محاسبه پرداخت‌های همان دوره
    //        // =====================================================

    //        decimal paidSoFar = 0m;

    //        if (selectedPeriodEntity != null)
    //        {
    //            paidSoFar = await _db.Set<StudentPayment>()
    //                .AsNoTracking()
    //                .Where(p =>
    //                    p.StudentId == item.Id &&
    //                    p.StudentTuitionPeriodId ==
    //                        selectedPeriodEntity.Id)
    //                .SumAsync(p => (decimal?)p.Amount) ?? 0m;
    //        }

    //        // =====================================================
    //        // 12) کنترل کاهش مبلغ مصوب
    //        // =====================================================

    //        if (selectedPeriodEntity != null &&
    //            approved < paidSoFar)
    //        {
    //            ModelState.AddModelError(
    //                nameof(model.ApprovedSixMonthTuition),
    //                "مبلغ شهریه مصوب نمی‌تواند کمتر از مجموع پرداخت‌های ثبت‌شده این دوره باشد."
    //            );
    //        }

    //        // =====================================================
    //        // 13) کنترل پرداخت جدید
    //        // =====================================================

    //        if (newPayment > 0m)
    //        {
    //            if (approved <= 0m)
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.NewPaymentAmount),
    //                    "برای ثبت پرداخت جدید، شهریه مصوب باید بیشتر از صفر باشد."
    //                );
    //            }
    //            else
    //            {
    //                var remaining = approved - paidSoFar;

    //                if (remaining <= 0m)
    //                {
    //                    ModelState.AddModelError(
    //                        nameof(model.NewPaymentAmount),
    //                        "شهریه این دوره قبلاً تسویه شده است."
    //                    );
    //                }
    //                else if (newPayment > remaining)
    //                {
    //                    ModelState.AddModelError(
    //                        nameof(model.NewPaymentAmount),
    //                        "مبلغ پرداخت جدید بیشتر از مانده شهریه این دوره است."
    //                    );
    //                }
    //            }

    //            if (selectedPeriodEntity == null &&
    //                !shouldCreateNewPeriod)
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.SelectedTuitionPeriodId),
    //                    "برای ثبت پرداخت، ابتدا یک دوره شهریه معتبر انتخاب یا ایجاد کنید."
    //                );
    //            }
    //        }

    //        // =====================================================
    //        // 14) بررسی نهایی اعتبارسنجی
    //        // =====================================================

    //        if (!ModelState.IsValid)
    //        {
    //            return await ReturnWithModelAsync(
    //                "اطلاعات شهریه یا پرداخت معتبر نیست. لطفاً مقادیر را بررسی کنید."
    //            );
    //        }

    //        // =====================================================
    //        // 15) اعتبارسنجی تصویر جدید
    //        // =====================================================

    //        if (model.Photo != null && model.Photo.Length > 0)
    //        {
    //            var ext = Path.GetExtension(
    //                model.Photo.FileName
    //            ).ToLowerInvariant();

    //            var allowed = new[]
    //            {
    //        ".jpg",
    //        ".jpeg",
    //        ".png",
    //        ".webp"
    //    };

    //            if (!allowed.Contains(ext))
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.Photo),
    //                    "فرمت تصویر مجاز نیست."
    //                );

    //                return await ReturnWithModelAsync();
    //            }

    //            if (model.Photo.Length > 2 * 1024 * 1024)
    //            {
    //                ModelState.AddModelError(
    //                    nameof(model.Photo),
    //                    "حجم تصویر نباید بیشتر از ۲ مگابایت باشد."
    //                );

    //                return await ReturnWithModelAsync();
    //            }
    //        }

    //        // =====================================================
    //        // 16) Transaction
    //        // =====================================================

    //        await using var tx = await _db.Database.BeginTransactionAsync();

    //        string? uploadedPhotoPath = null;

    //        try
    //        {
    //            // =================================================
    //            // 16-1) ثبت تصویر جدید
    //            // =================================================

    //            if (model.Photo != null && model.Photo.Length > 0)
    //            {
    //                var ext = Path.GetExtension(
    //                    model.Photo.FileName
    //                ).ToLowerInvariant();

    //                var uploads = Path.Combine(
    //                    _env.WebRootPath!,
    //                    "uploads",
    //                    "students"
    //                );

    //                Directory.CreateDirectory(uploads);

    //                var fileName = $"{Guid.NewGuid()}{ext}";
    //                var path = Path.Combine(uploads, fileName);

    //                await using (var fs = new FileStream(
    //                    path,
    //                    FileMode.CreateNew))
    //                {
    //                    await model.Photo.CopyToAsync(fs);
    //                }

    //                uploadedPhotoPath =
    //                    $"/uploads/students/{fileName}";

    //                item.PhotoPath = uploadedPhotoPath;
    //            }

    //            // =================================================
    //            // 16-2) ویرایش اطلاعات اصلی دانش‌آموز
    //            // =================================================

    //            item.FirstName = model.FirstName;
    //            item.LastName = model.LastName;
    //            item.FatherName = model.FatherName;
    //            item.SchoolName = model.SchoolName;
    //            item.Grade = model.Grade;
    //            item.CoachName = model.CoachName;

    //            item.NationalCode = nationalCode;
    //            item.ClassId = model.ClassId;

    //            item.HomeAddress = model.HomeAddress;

    //            item.StudentPhone = model.StudentPhone;
    //            item.FatherPhone = model.FatherPhone;
    //            item.MotherPhone = model.MotherPhone;

    //            item.IsParentInEitaa = model.IsParentInEitaa;

    //            item.FatherJob = model.FatherJob;
    //            item.MotherJob = model.MotherJob;

    //            item.LastAverageScore = model.LastAverageScore;
    //            item.LastAverageDescription =
    //                model.LastAverageDescription;

    //            item.OwnershipStatus =
    //                model.OwnershipStatus ?? OwnershipStatus.Owner;

    //            item.InactiveReason = model.InactiveReason;
    //            item.WorkgroupName = model.WorkgroupName;

    //            item.ConsentForm = model.ConsentForm;
    //            item.StudentInterviewForm =
    //                model.StudentInterviewForm;

    //            item.ParentInterviewForm =
    //                model.ParentInterviewForm;

    //            item.TalentTest = model.TalentTest;
    //            item.PsychologyForm = model.PsychologyForm;
    //            item.IQTest = model.IQTest;
    //            item.WarkTest = model.WarkTest;

    //            item.IsActive = model.IsActive;

    //            item.BirthDate = birthDate;
    //            item.EntryDate = entryDate;

    //            // =================================================
    //            // 16-3) ایجاد یا ویرایش مصوبه شهریه
    //            // =================================================

    //            StudentTuitionPeriod? targetPeriod =
    //                selectedPeriodEntity;

    //            if (targetPeriod != null)
    //            {
    //                // فقط مبلغ مصوب تغییر می‌کند.
    //                // سال و نیم‌سال ثابت باقی می‌مانند.

    //                targetPeriod.ApprovedAmount = approved;
    //            }
    //            else if (shouldCreateNewPeriod)
    //            {
    //                targetPeriod = new StudentTuitionPeriod
    //                {
    //                    StudentId = item.Id,

    //                    PersianYear =
    //                        model.TuitionPersianYear!.Value,

    //                    HalfYear =
    //                        model.TuitionHalfYear!.Value,

    //                    ApprovedAmount = approved,

    //                    ApprovedAt = DateTime.Now
    //                };

    //                _db.Set<StudentTuitionPeriod>()
    //                    .Add(targetPeriod);

    //                // دریافت شناسه مصوبه جدید
    //                await _db.SaveChangesAsync();
    //            }

    //            // =================================================
    //            // 16-4) ثبت پرداخت جدید
    //            // =================================================

    //            if (newPayment > 0m)
    //            {
    //                if (targetPeriod == null)
    //                {
    //                    throw new InvalidOperationException(
    //                        "دوره شهریه معتبر برای ثبت پرداخت یافت نشد."
    //                    );
    //                }

    //                var payment = new StudentPayment
    //                {
    //                    StudentId = item.Id,

    //                    StudentTuitionPeriodId = targetPeriod.Id,

    //                    Amount = newPayment,

    //                    PaidAt = DateTime.Now,

    //                    Note = "پرداخت ثبت‌شده از صفحه ویرایش"
    //                };

    //                _db.Set<StudentPayment>().Add(payment);
    //            }

    //            // =================================================
    //            // 16-5) همگام‌سازی موقت فیلدهای قدیمی Student
    //            // =================================================

    //            if (targetPeriod != null)
    //            {
    //                var totalPaid = paidSoFar + newPayment;

    //                item.ApprovedSixMonthTuition =
    //                    targetPeriod.ApprovedAmount;

    //                item.PaidAmountSoFar = totalPaid;

    //                item.PaymentStatus =
    //                    targetPeriod.ApprovedAmount <= 0m
    //                        ? PaymentStatus.Unpaid
    //                        : totalPaid <= 0m
    //                            ? PaymentStatus.Unpaid
    //                            : totalPaid >= targetPeriod.ApprovedAmount
    //                                ? PaymentStatus.Paid
    //                                : PaymentStatus.InProgress;
    //            }

    //            // =================================================
    //            // 16-6) ذخیره نهایی
    //            // =================================================

    //            await _db.SaveChangesAsync();

    //            await tx.CommitAsync();

    //            TempData["SuccessMessage"] =
    //                "اطلاعات دانش‌آموز با موفقیت ویرایش شد.";

    //            return RedirectToAction(nameof(Index));
    //        }
    //        catch (DbUpdateConcurrencyException)
    //        {
    //            await tx.RollbackAsync();

    //            // حذف تصویر جدید در صورت ناموفق بودن ذخیره
    //            if (!string.IsNullOrWhiteSpace(uploadedPhotoPath))
    //            {
    //                var physicalPath = Path.Combine(
    //                    _env.WebRootPath!,
    //                    uploadedPhotoPath.TrimStart('/')
    //                        .Replace('/', Path.DirectorySeparatorChar)
    //                );

    //                if (System.IO.File.Exists(physicalPath))
    //                {
    //                    System.IO.File.Delete(physicalPath);
    //                }
    //            }

    //            return await ReturnWithModelAsync(
    //                "این رکورد توسط کاربر دیگری تغییر کرده است. لطفاً صفحه را رفرش کنید و دوباره تلاش کنید."
    //            );
    //        }
    //        catch (Exception)
    //        {
    //            await tx.RollbackAsync();

    //            // حذف تصویر جدید در صورت ناموفق بودن ذخیره
    //            if (!string.IsNullOrWhiteSpace(uploadedPhotoPath))
    //            {
    //                var physicalPath = Path.Combine(
    //                    _env.WebRootPath!,
    //                    uploadedPhotoPath.TrimStart('/')
    //                        .Replace('/', Path.DirectorySeparatorChar)
    //                );

    //                if (System.IO.File.Exists(physicalPath))
    //                {
    //                    System.IO.File.Delete(physicalPath);
    //                }
    //            }

    //            return await ReturnWithModelAsync(
    //                "خطا در ویرایش اطلاعات دانش‌آموز یا ثبت شهریه و پرداخت. لطفاً دوباره تلاش کنید."
    //            );
    //        }
    //    }

    //    [HttpPost]
    //    [ValidateAntiForgeryToken]
    //    public async Task<IActionResult> DeleteConfirmed(
    //        Data.VModels.Students.StudentDeleteViewModel model,
    //        [FromServices] IHubContext<StudentsHub> hub)
    //    {
    //        // 1) اعتبارسنجی مدل
    //        if (!ModelState.IsValid)
    //        {
    //            TempData["Notify"] = System.Text.Json.JsonSerializer.Serialize(new
    //            {
    //                Type = "error",
    //                Message = "اطلاعات ارسال‌شده نامعتبر است. لطفاً مجدداً تلاش کنید."
    //            });
    //            return RedirectToAction(nameof(Index));
    //        }

    //        // 2) بازیابی رکورد (از جمله رکوردهای فیلتر شده، در صورت وجود فیلتر سراسری)
    //        var student = await _db.Students
    //            .IgnoreQueryFilters()
    //            .FirstOrDefaultAsync(s => s.Id == model.Id);

    //        if (student == null)
    //        {
    //            TempData["Notify"] = System.Text.Json.JsonSerializer.Serialize(new
    //            {
    //                Type = "error",
    //                Message = "دانش‌آموز مورد نظر یافت نشد."
    //            });
    //            return RedirectToAction(nameof(Index));
    //        }

    //        // 3) اگر قبلاً غیرفعال شده بود، پیام مناسب بده و کار را ادامه نده
    //        if (!student.IsActive)
    //        {
    //            TempData["Notify"] = System.Text.Json.JsonSerializer.Serialize(new
    //            {
    //                Type = "info",
    //                Message = $"دانش‌آموز {student.FirstName} {student.LastName} قبلاً غیرفعال شده است."
    //            });
    //            return RedirectToAction(nameof(Index));
    //        }

    //        // 4) اعمال تغییرات
    //        student.IsActive = false;
    //        student.InactiveReason = model.InactiveReason;
    //        student.DeletedAt = DateTime.UtcNow;

    //        // 5) ذخیره‌سازی با هندل استثناها
    //        try
    //        {
    //            await _db.SaveChangesAsync();
    //        }
    //        catch (DbUpdateConcurrencyException ex)
    //        {
    //            _logger?.LogError(ex, "Concurrency error while deactivating student {StudentId}", model.Id);
    //            TempData["Notify"] = System.Text.Json.JsonSerializer.Serialize(new
    //            {
    //                Type = "error",
    //                Message = "عملیات به‌دلیل تغییر هم‌زمان داده انجام نشد. لطفاً صفحه را مجدداً بارگذاری و تلاش کنید."
    //            });
    //            return RedirectToAction(nameof(Index));
    //        }
    //        catch (DbUpdateException ex)
    //        {
    //            _logger?.LogError(ex, "Database error while deactivating student {StudentId}", model.Id);
    //            TempData["Notify"] = System.Text.Json.JsonSerializer.Serialize(new
    //            {
    //                Type = "error",
    //                Message = "خطا در ذخیره‌سازی داده رخ داد. لطفاً بعداً مجدداً تلاش کنید."
    //            });
    //            return RedirectToAction(nameof(Index));
    //        }

    //        // 6) ارسال اعلان real-time به تمام کاربران
    //        try
    //        {
    //            var total = await _db.Students.CountAsync();
    //            var inactive = await _db.Students.CountAsync(x => !x.IsActive);
    //            var active = total - inactive;

    //            await hub.Clients.All.SendAsync("StudentDeactivated", new
    //            {
    //                id = student.Id,
    //                firstName = student.FirstName,
    //                lastName = student.LastName,
    //                reason = student.InactiveReason,
    //                stats = new { total, inactive, active }
    //            });
    //        }
    //        catch (Exception ex)
    //        {
    //            _logger?.LogWarning(ex, "Failed to send StudentDeactivated hub message for student {StudentId}", student.Id);
    //        }

    //        // 7) پیام موفقیت جهت نمایش در UI
    //        TempData["Notify"] = System.Text.Json.JsonSerializer.Serialize(new
    //        {
    //            Type = "success",
    //            Message = $"دانش‌آموز {student.FirstName} {student.LastName} با موفقیت غیرفعال شد."
    //        });

    //        return RedirectToAction(nameof(Index));
    //    }

    //    // ---------------- Restore (POST) ----------------
    //    [HttpPost]
    //    [ValidateAntiForgeryToken]
    //    public async Task<IActionResult> Restore(int id, [FromServices] IHubContext<StudentsHub> hub)
    //    {
    //        if (id <= 0)
    //        {
    //            TempData["Notify"] = JsonSerializer.Serialize(new { Type = "error", Message = "درخواست نامعتبر است." });
    //            return RedirectToAction(nameof(Index));
    //        }

    //        try
    //        {
    //            var student = await _db.Students.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == id);
    //            if (student == null)
    //            {
    //                TempData["Notify"] = JsonSerializer.Serialize(new { Type = "error", Message = "دانش‌آموز مورد نظر یافت نشد." });
    //                return RedirectToAction(nameof(Index));
    //            }

    //            student.IsActive = true;
    //            // اگر خواستی InactiveReason پاک شود: student.InactiveReason = null;
    //            student.DeletedAt = null;
    //            student.DeletedBy = User?.Identity?.Name;

    //            _db.Students.Update(student);
    //            await _db.SaveChangesAsync();

    //            var dto = new
    //            {
    //                id = student.Id,
    //                firstName = student.FirstName,
    //                lastName = student.LastName,
    //                isActive = student.IsActive,
    //                inactiveReason = student.InactiveReason ?? ""
    //            };

    //            try
    //            {
    //                await hub.Clients.All.SendAsync("StudentRestored", dto);
    //            }
    //            catch (Exception hubEx)
    //            {
    //                _logger?.LogError(hubEx, "Failed to send StudentRestored via hub for Id:{Id}", student.Id);
    //            }

    //            TempData["Notify"] = JsonSerializer.Serialize(new { Type = "success", Message = "دانش‌آموز با موفقیت فعال شد." });
    //            return RedirectToAction(nameof(Index));
    //        }
    //        catch (Exception ex)
    //        {
    //            _logger?.LogError(ex, "Exception in Restore for Id: {Id}", id);
    //            TempData["Notify"] = JsonSerializer.Serialize(new { Type = "error", Message = "خطا در فعال‌سازی مجدد." });
    //            return RedirectToAction(nameof(Index));
    //        }
    //    }

    //    // ---------------- Hard Delete (POST) ----------------
    //    [HttpPost]
    //    [ValidateAntiForgeryToken]
    //    public async Task<IActionResult> HardDelete(int id)
    //    {
    //        var item = await _db.Students.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Id == id);
    //        if (item == null)
    //        {
    //            TempData["ErrorMessage"] = "دانش‌آموز یافت نشد.";
    //            return RedirectToAction(nameof(Archive));
    //        }

    //        try
    //        {
    //            _db.Students.Remove(item);
    //            await _db.SaveChangesAsync();

    //            await _hub.Clients.All.SendAsync("StudentHardDeleted", new { id = id });

    //            TempData["SuccessMessage"] = "دانش‌آموز به‌صورت دائمی حذف شد.";
    //            return RedirectToAction(nameof(Archive));
    //        }
    //        catch (Exception ex)
    //        {
    //            _logger.LogError(ex, "Error hard-deleting student {Id}", id);
    //            TempData["ErrorMessage"] = "خطا در حذف دائمی.";
    //            return RedirectToAction(nameof(Archive));
    //        }
    //    }

    //    private object MapToDto(Student s)
    //    {
    //        return new
    //        {
    //            id = s.Id,
    //            firstName = s.FirstName,
    //            lastName = s.LastName,
    //            fatherName = s.FatherName,
    //            nationalCode = s.NationalCode,
    //            grade = s.Grade,
    //            schoolName = s.SchoolName,
    //            coachName = s.CoachName,
    //            photo = s.PhotoPath ?? "/uploads/students/default.png",
    //            isActive = s.IsActive,
    //            className = s.Class != null ? s.Class.Name : "",
    //            paymentStatus = (byte)s.PaymentStatus,
    //            entryDateShamsi = PersianDateConverter.ToShamsiString(s.EntryDate),
    //            birthDateShamsi = PersianDateConverter.ToShamsiString(s.BirthDate)
    //        };
    //    }

    //    // ---------------- گزارش گیری بر اساس کد ملی دانش آموز ----------------
    //    [HttpGet]
    //    public async Task<IActionResult> ReportDataByNationalCode(string nationalCode)
    //    {
    //        nationalCode = (nationalCode ?? "").Trim();

    //        if (string.IsNullOrWhiteSpace(nationalCode))
    //            return BadRequest(new { ok = false, message = "کد ملی ارسال نشده است." });

    //        var s = await _db.Students
    //            .Include(x => x.Class)
    //            .AsNoTracking()
    //            .IgnoreQueryFilters()
    //            .FirstOrDefaultAsync(x => x.NationalCode == nationalCode);

    //        if (s == null)
    //            return NotFound(new { ok = false, message = "دانش‌آموزی با این کد ملی یافت نشد." });

    //        // ---- تبدیل enum ها به متن ----
    //        string paymentStatusText = s.PaymentStatus switch
    //        {
    //            PaymentStatus.Paid => "پرداخت شده",
    //            PaymentStatus.InProgress => "در حال پرداخت",
    //            _ => "پرداخت نشده"
    //        };

    //        string ownershipStatusText = s.OwnershipStatus switch
    //        {
    //            OwnershipStatus.Owner => "مالک",
    //            OwnershipStatus.Tenant => "مستأجر",
    //            _ => "ثبت نشده"
    //        };

    //        // ---- خروجی نهایی سازگار با JS ----
    //        return Ok(new
    //        {
    //            ok = true,
    //            payload = new
    //            {
    //                student = new
    //                {
    //                    id = s.Id,
    //                    fullName = $"{s.FirstName} {s.LastName}",
    //                    status = s.IsActive ? "فعال" : "غیرفعال",

    //                    birthDateShamsi = PersianDateConverter.ToShamsiString(s.BirthDate),
    //                    entryDateShamsi = PersianDateConverter.ToShamsiString(s.EntryDate),

    //                    grade = s.Grade,
    //                    schoolName = s.SchoolName,
    //                    coachName = s.CoachName,
    //                    nationalCode = s.NationalCode,
    //                    inactiveReason = s.InactiveReason,

    //                    // 💰 شهریه
    //                    paymentStatusText = paymentStatusText,
    //                    approvedSixMonthTuitionText = s.ApprovedSixMonthTuition.HasValue
    //                        ? $"{s.ApprovedSixMonthTuition.Value:N0} تومان"
    //                        : "ثبت نشده",

    //                    paidAmountSoFarText = s.PaidAmountSoFar.HasValue
    //                        ? $"{s.PaidAmountSoFar.Value:N0} تومان"
    //                        : "ثبت نشده",

    //                    // ℹ️ اطلاعات تکمیلی
    //                    ownershipStatusText = ownershipStatusText,
    //                    studentPhone = s.StudentPhone,
    //                    fatherPhone = s.FatherPhone,
    //                    motherPhone = s.MotherPhone,
    //                    fatherJob = s.FatherJob,
    //                    motherJob = s.MotherJob,
    //                    lastAverageScore = s.LastAverageScore,
    //                    lastAverageDescription = s.LastAverageDescription,
    //                    homeAddress = s.HomeAddress,

    //                    // 🌐 شبکه اجتماعی
    //                    isParentInEitaaText = s.IsParentInEitaa ? "عضو هستند" : "عضو نیستند",

    //                    // 🖼️ تصویر
    //                    photoSrc = string.IsNullOrWhiteSpace(s.PhotoPath)
    //                        ? "/uploads/students/default.png"
    //                        : s.PhotoPath,

    //                    // 🧾 فرم‌ها (JS دقیقاً اینجا را می‌خواند)
    //                    forms = new[]
    //                    {
    //                new { label = "فرم تعهدنامه", value = s.ConsentForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
    //                new { label = "فرم مصاحبه دانش‌آموز", value = s.StudentInterviewForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
    //                new { label = "فرم مصاحبه والدین", value = s.ParentInterviewForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
    //                new { label = "آزمون استعدادیابی", value = s.TalentTest == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
    //                new { label = "فرم روانشناسی", value = s.PsychologyForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
    //                new { label = "آزمون هوش", value = s.IQTest == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
    //                new { label = "آزمون وارک", value = s.WarkTest == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
    //            }
    //                }
    //            }
    //        });
    //    }

    //    [HttpGet]
    //    public async Task<IActionResult> ReportDataByStudentId(int id)
    //    {
    //        var s = await _db.Students
    //            .IgnoreQueryFilters()
    //            .Include(x => x.Class)
    //            .AsNoTracking()
    //            .FirstOrDefaultAsync(x => x.Id == id);

    //        if (s == null)
    //            return Json(new { ok = false, message = "دانش‌آموز یافت نشد." });

    //        // ✅ منبع حقیقت پرداخت
    //        var paidSum = await _db.StudentPayments
    //            .AsNoTracking()
    //            .Where(p => p.StudentId == id)
    //            .SumAsync(p => (decimal?)p.Amount) ?? 0m;

    //        var approved = s.ApprovedSixMonthTuition ?? 0m;

    //        // محاسبه وضعیت
    //        string paymentStatusText;
    //        if (approved <= 0 || paidSum <= 0) paymentStatusText = "پرداخت نشده";
    //        else if (paidSum >= approved) paymentStatusText = "پرداخت شده";
    //        else paymentStatusText = "در حال پرداخت";

    //        var clampedPaid = (approved > 0 && paidSum > approved) ? approved : paidSum;

    //        return Json(new
    //        {
    //            ok = true,
    //            payload = new
    //            {
    //                student = new
    //                {
    //                    fullName = (s.FirstName + " " + s.LastName).Trim(),
    //                    status = s.IsActive ? "فعال" : "غیرفعال",
    //                    birthDateShamsi = PersianDateConverter.ToShamsiString(s.BirthDate),
    //                    entryDateShamsi = PersianDateConverter.ToShamsiString(s.EntryDate),
    //                    grade = s.Grade,
    //                    schoolName = s.SchoolName,
    //                    coachName = s.CoachName,
    //                    nationalCode = s.NationalCode,
    //                    inactiveReason = s.InactiveReason,

    //                    // ✅ پرداخت محاسبه‌ای
    //                    paymentStatusText = paymentStatusText,
    //                    approvedSixMonthTuition = approved > 0 ? approved : (decimal?)null,
    //                    paidAmountSoFar = clampedPaid > 0 ? clampedPaid : (decimal?)null,

    //                    ownershipStatusText = s.OwnershipStatus == OwnershipStatus.Owner ? "مالک" : "مستأجر",
    //                    studentPhone = s.StudentPhone,
    //                    fatherPhone = s.FatherPhone,
    //                    motherPhone = s.MotherPhone,
    //                    fatherJob = s.FatherJob,
    //                    motherJob = s.MotherJob,
    //                    lastAverageScore = s.LastAverageScore,
    //                    lastAverageDescription = s.LastAverageDescription,
    //                    homeAddress = s.HomeAddress,
    //                    isParentInEitaaText = s.IsParentInEitaa ? "عضو هستند" : "عضو نیستند",
    //                    photo = string.IsNullOrWhiteSpace(s.PhotoPath) ? "/uploads/students/default.png" : s.PhotoPath
    //                },
    //                forms = new[]
    //                {
    //            new { label = "فرم تعهدنامه", value = (s.ConsentForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده") },
    //            new { label = "فرم مصاحبه دانش‌آموز", value = (s.StudentInterviewForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده") },
    //            new { label = "فرم مصاحبه والدین", value = (s.ParentInterviewForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده") },
    //            new { label = "آزمون استعدادیابی", value = (s.TalentTest == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده") },
    //            new { label = "فرم روانشناسی", value = (s.PsychologyForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده") },
    //            new { label = "آزمون هوش", value = (s.IQTest == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده") },
    //            new { label = "آزمون وارک", value = (s.WarkTest == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده") }
    //        }
    //            }
    //        });
    //    }

    //    // ---------------- لیست/جستجو برای انتخاب دانش‌آموز داخل Swal ----------------
    //    [HttpGet]
    //    public async Task<IActionResult> StudentsLookup(string? q)
    //    {
    //        q = (q ?? "").Trim();

    //        if (q.Length < 2)
    //            return Ok(new { ok = true, items = Array.Empty<object>() });

    //        var items = await _db.Students
    //            .AsNoTracking()
    //            .IgnoreQueryFilters()
    //            .Where(s =>
    //                (s.FirstName + " " + s.LastName).Contains(q) ||
    //                (s.NationalCode ?? "").Contains(q))
    //            .OrderBy(s => s.LastName).ThenBy(s => s.FirstName)
    //            .Select(s => new
    //            {
    //                nationalCode = s.NationalCode,
    //                fullName = (s.FirstName ?? "") + " " + (s.LastName ?? "")
    //            })
    //            .Take(30)
    //            .ToListAsync();

    //        return Ok(new { ok = true, items });
    //    }

    //    // ---------------- متد مربوط به محاسبه پرداختی ها و هزینه های دانش آموز ----------------
    //    private async Task SyncStudentPaymentFieldsAsync(Student student)
    //    {
    //        var approved = student.ApprovedSixMonthTuition ?? 0m;

    //        var paidSum = await _db.StudentPayments
    //            .Where(p => p.StudentId == student.Id)
    //            .SumAsync(p => (decimal?)p.Amount) ?? 0m;

    //        // clamp
    //        var clampedPaid = approved > 0 ? Math.Min(paidSum, approved) : 0m;

    //        student.PaidAmountSoFar = approved > 0 ? clampedPaid : null;

    //        if (approved <= 0m) student.PaymentStatus = PaymentStatus.Unpaid;
    //        else if (paidSum <= 0m) student.PaymentStatus = PaymentStatus.Unpaid;
    //        else if (paidSum >= approved) student.PaymentStatus = PaymentStatus.Paid;
    //        else student.PaymentStatus = PaymentStatus.InProgress;
    //    }

    //    // ---------------- StudentPayments متد مربوط به حذف فیزیکی و دائم سابقه پرداخت مشخص از جدول ----------------
    //    [HttpPost]
    //    [ValidateAntiForgeryToken]
    //    public async Task<IActionResult> DeleteStudentPayment(long paymentId, int studentId)
    //    {
    //        if (paymentId <= 0 || studentId <= 0)
    //        {
    //            return Json(new
    //            {
    //                success = false,
    //                message = "شناسه پرداخت یا دانش‌آموز معتبر نیست."
    //            });
    //        }

    //        var student = await _db.Students
    //            .IgnoreQueryFilters()
    //            .FirstOrDefaultAsync(s => s.Id == studentId);

    //        if (student == null)
    //        {
    //            return Json(new
    //            {
    //                success = false,
    //                message = "دانش‌آموز مورد نظر یافت نشد."
    //            });
    //        }

    //        var payment = await _db.StudentPayments
    //            .FirstOrDefaultAsync(p =>
    //                p.Id == paymentId &&
    //                p.StudentId == studentId);

    //        if (payment == null)
    //        {
    //            return Json(new
    //            {
    //                success = false,
    //                message = "سابقه پرداخت مورد نظر یافت نشد."
    //            });
    //        }

    //        var periodId = payment.StudentTuitionPeriodId;

    //        if (periodId.HasValue)
    //        {
    //            var periodExists = await _db.StudentTuitionPeriods
    //                .AsNoTracking()
    //                .AnyAsync(p =>
    //                    p.Id == periodId.Value &&
    //                    p.StudentId == studentId);

    //            if (!periodExists)
    //            {
    //                return Json(new
    //                {
    //                    success = false,
    //                    message = "دوره شهریه مرتبط با این پرداخت معتبر نیست."
    //                });
    //            }
    //        }

    //        await using var transaction =
    //            await _db.Database.BeginTransactionAsync();

    //        try
    //        {
    //            _db.StudentPayments.Remove(payment);

    //            await _db.SaveChangesAsync();

    //            decimal approved = 0m;
    //            decimal paid = 0m;

    //            if (periodId.HasValue)
    //            {
    //                var period = await _db.StudentTuitionPeriods
    //                    .AsNoTracking()
    //                    .FirstAsync(p =>
    //                        p.Id == periodId.Value &&
    //                        p.StudentId == studentId);

    //                approved = period.ApprovedAmount;

    //                paid = await _db.StudentPayments
    //                    .AsNoTracking()
    //                    .Where(p =>
    //                        p.StudentId == studentId &&
    //                        p.StudentTuitionPeriodId == periodId.Value)
    //                    .SumAsync(p => (decimal?)p.Amount) ?? 0m;
    //            }

    //            // هماهنگ‌سازی فیلدهای قدیمی Student
    //            // فقط بر اساس آخرین دوره ثبت‌شده

    //            var latestPeriod = await _db.StudentTuitionPeriods
    //                .AsNoTracking()
    //                .Where(p => p.StudentId == studentId)
    //                .OrderByDescending(p => p.PersianYear)
    //                .ThenByDescending(p => p.HalfYear)
    //                .FirstOrDefaultAsync();

    //            if (latestPeriod != null)
    //            {
    //                var latestPaid = await _db.StudentPayments
    //                    .AsNoTracking()
    //                    .Where(p =>
    //                        p.StudentId == studentId &&
    //                        p.StudentTuitionPeriodId == latestPeriod.Id)
    //                    .SumAsync(p => (decimal?)p.Amount) ?? 0m;

    //                student.ApprovedSixMonthTuition =
    //                    latestPeriod.ApprovedAmount;

    //                student.PaidAmountSoFar = latestPaid;

    //                student.PaymentStatus =
    //                    latestPeriod.ApprovedAmount <= 0m || latestPaid <= 0m
    //                        ? PaymentStatus.Unpaid
    //                        : latestPaid >= latestPeriod.ApprovedAmount
    //                            ? PaymentStatus.Paid
    //                            : PaymentStatus.InProgress;
    //            }
    //            else
    //            {
    //                student.ApprovedSixMonthTuition = null;
    //                student.PaidAmountSoFar = null;
    //                student.PaymentStatus = PaymentStatus.Unpaid;
    //            }

    //            await _db.SaveChangesAsync();

    //            await transaction.CommitAsync();

    //            return Json(new
    //            {
    //                success = true,
    //                message = "سابقه پرداخت با موفقیت حذف شد.",
    //                periodId,
    //                approved,
    //                paid,
    //                remaining = Math.Max(approved - paid, 0m),
    //                paymentStatus =
    //                    approved <= 0m || paid <= 0m
    //                        ? "پرداخت نشده"
    //                        : paid >= approved
    //                            ? "پرداخت شده"
    //                            : "در حال پرداخت"
    //            });
    //        }
    //        catch (DbUpdateConcurrencyException)
    //        {
    //            await transaction.RollbackAsync();

    //            return Json(new
    //            {
    //                success = false,
    //                message = "این پرداخت توسط کاربر دیگری تغییر کرده است. صفحه را به‌روزرسانی کنید."
    //            });
    //        }
    //        catch (Exception)
    //        {
    //            await transaction.RollbackAsync();

    //            return Json(new
    //            {
    //                success = false,
    //                message = "خطا در حذف سابقه پرداخت. لطفاً دوباره تلاش کنید."
    //            });
    //        }
    //    }

    //}
}
