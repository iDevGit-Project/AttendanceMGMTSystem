using Attendance.Data.Conext;
using Attendance.Data.Entities;
using Attendance.Data.Entities.Attendance.Data.Entities;
using Attendance.Data.VModels;
using Attendance.Data.VModels.Students;
using Attendance.Web.Helpers;
using Attendance.Web.Hubs;
using Attendance.Web.Services;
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

        public StudentsController(
            ApplicationDbContext db,
            IWebHostEnvironment env,
            ILogger<StudentsController> logger,
            IHubContext<StudentsHub> hub)
        {
            _db = db;
            _env = env;
            _logger = logger;
            _hub = hub;
        }

        //public async Task<IActionResult> Index(int page = 1, int pageSize = 5, string? search = null)
        //{
        //    if (page < 1) page = 1;
        //    var allowedPageSizes = new[] { 5, 10, 25, 50 };
        //    if (!allowedPageSizes.Contains(pageSize)) pageSize = 5;

        //    // پایه query (برای لیست واقعی که نمایش می‌دهی)
        //    var query = _db.Students.AsQueryable();

        //    if (!string.IsNullOrWhiteSpace(search))
        //    {
        //        var q = search.Trim();
        //        query = query.Where(s =>
        //            s.FirstName.Contains(q) ||
        //            s.LastName.Contains(q) ||
        //            (s.NationalCode ?? "").Contains(q)
        //        );
        //    }

        //    // ===== آمار واقعی از کل دیتابیس (نادیده گرفتن فیلترهای سراسری) =====
        //    var totalStudents = await _db.Students.IgnoreQueryFilters().CountAsync();
        //    var inactiveStudents = await _db.Students.IgnoreQueryFilters().CountAsync(s => !s.IsActive);
        //    // ActiveStudents را ست نکن؛ در ViewModel محاسبه می‌شود.

        //    // صفحه‌بندی برای نمایش لیست (با احترام به search)
        //    var totalPages = (int)Math.Ceiling(totalStudents / (double)pageSize);
        //    if (totalPages == 0) totalPages = 1;
        //    if (page > totalPages) page = totalPages;

        //    var pageEntities = await query
        //        .Include(s => s.Class)
        //        .OrderBy(s => s.LastName)
        //        .Skip((page - 1) * pageSize)
        //        .Take(pageSize)
        //        .AsNoTracking()
        //        .ToListAsync();

        //    var students = pageEntities.Select(s => new StudentListItemViewModel
        //    {
        //        Id = s.Id,
        //        Photo = s.PhotoPath ?? "/uploads/students/default.png",
        //        FirstName = s.FirstName,
        //        LastName = s.LastName,
        //        NationalCode = s.NationalCode,
        //        Grade = s.Grade,
        //        SchoolName = s.SchoolName,
        //        CoachName = s.CoachName,
        //        IsActive = s.IsActive,
        //        InactiveReason = s.InactiveReason,
        //        ClassId = s.ClassId,
        //        ClassName = s.Class != null ? s.Class.Name : "",
        //        PaymentStatus = s.PaymentStatus,
        //        EntryDateShamsi = PersianDateConverter.ToShamsiString(s.EntryDate),
        //        BirthDateShamsi = PersianDateConverter.ToShamsiString(s.BirthDate),
        //        WorkgroupName = s.WorkgroupName,
        //        ConsentForm = s.ConsentForm,
        //        StudentInterviewForm = s.StudentInterviewForm,
        //        ParentInterviewForm = s.ParentInterviewForm,
        //        TalentTest = s.TalentTest,
        //        PsychologyForm = s.PsychologyForm,
        //        IQTest = s.IQTest,
        //        WarkTest = s.WarkTest,

        //        // === new fields (جدید اضافه‌شده) ===
        //        HomeAddress = s.HomeAddress,
        //        StudentPhone = s.StudentPhone,
        //        FatherPhone = s.FatherPhone,
        //        MotherPhone = s.MotherPhone,
        //        IsParentInEitaa = s.IsParentInEitaa,
        //        FatherJob = s.FatherJob,
        //        MotherJob = s.MotherJob,
        //        PaidAmountSoFar = s.PaidAmountSoFar,
        //        OwnershipStatus = s.OwnershipStatus,
        //        LastAverageScore = s.LastAverageScore,
        //        LastAverageDescription = s.LastAverageDescription,
        //        ApprovedSixMonthTuition = s.ApprovedSixMonthTuition,

        //    }).ToList();

        //    var vm = new StudentsIndexViewModel
        //    {
        //        Students = students,
        //        TotalStudents = totalStudents,
        //        InactiveStudents = inactiveStudents,
        //        Page = page,
        //        PageSize = pageSize,
        //        TotalPages = totalPages,
        //        Search = search
        //    };

        //    if (Request.Headers["X-Requested-With"] == "XMLHttpRequest")
        //    {
        //        return PartialView("Index", vm);
        //    }

        //    return View(vm);
        //}

        public async Task<IActionResult> Index(int page = 1, int pageSize = 5, string? search = null)
        {
            if (page < 1) page = 1;
            var allowedPageSizes = new[] { 5, 10, 25, 50 };
            if (!allowedPageSizes.Contains(pageSize)) pageSize = 5;

            // پایه query (لیست واقعی)
            var query = _db.Students
                .Include(s => s.Class)
                .AsNoTracking()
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

            // ================== آمار ==================
            // آمار کل از کل دیتابیس (نه search)
            var totalStudents = await _db.Students.IgnoreQueryFilters().CountAsync();
            var inactiveStudents = await _db.Students.IgnoreQueryFilters().CountAsync(s => !s.IsActive);

            // ================== Pagination صحیح ==================
            var filteredCount = await query.CountAsync(); // تعداد بعد از search

            var totalPages = (int)Math.Ceiling(filteredCount / (double)pageSize);
            if (totalPages == 0) totalPages = 1;
            if (page > totalPages) page = totalPages;

            var pageEntities = await query
                .OrderBy(s => s.LastName)
                .ThenBy(s => s.FirstName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var students = pageEntities.Select(s => new StudentListItemViewModel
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
                ClassName = s.Class?.Name ?? "",

                // ✅ Cache-based payment (سریع برای لیست)
                PaymentStatus = s.PaymentStatus,
                PaidAmountSoFar = s.PaidAmountSoFar,
                ApprovedSixMonthTuition = s.ApprovedSixMonthTuition,

                EntryDateShamsi = PersianDateConverter.ToShamsiString(s.EntryDate),
                BirthDateShamsi = PersianDateConverter.ToShamsiString(s.BirthDate),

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
            var totalCount = await _db.Students.CountAsync();
            var inactiveCount = await _db.Students.CountAsync(s => !s.IsActive);

            var entities = await _db.Students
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
                EntryDateShamsi = PersianDateConverter.ToShamsiString(s.EntryDate),
                BirthDateShamsi = PersianDateConverter.ToShamsiString(s.BirthDate)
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
                EntryDateShamsi = PersianDateConverter.ToShamsiString(s.EntryDate),
                BirthDateShamsi = PersianDateConverter.ToShamsiString(s.BirthDate)
            }).ToList();

            return View("Archive", students);
        }

        public async Task<IActionResult> Details(int id)
        {
            var s = await _db.Students
                .IgnoreQueryFilters()
                .Include(x => x.Class)
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == id);

            if (s == null) return NotFound();

            // ریز پرداخت‌ها (برای نمایش در Details)
            var payments = await _db.StudentPayments
                .AsNoTracking()
                .Where(p => p.StudentId == s.Id)
                .OrderByDescending(p => p.PaidAt)
                .Select(p => new
                {
                    p.Id,
                    p.Amount,
                    p.PaidAt,
                    p.Note
                })
                .ToListAsync();

            // جمع پرداخت‌ها (منبع حقیقت)
            var paidSum = payments.Sum(x => (decimal)x.Amount);

            var approved = s.ApprovedSixMonthTuition ?? 0m;

            PaymentStatus finalStatus;
            decimal? finalPaidAmountSoFar;

            if (approved <= 0)
            {
                finalStatus = PaymentStatus.Unpaid;
                finalPaidAmountSoFar = paidSum > 0 ? paidSum : null;
            }
            else
            {
                var clampedPaid = paidSum > approved ? approved : paidSum;
                finalPaidAmountSoFar = clampedPaid > 0 ? clampedPaid : null;

                if (clampedPaid <= 0) finalStatus = PaymentStatus.Unpaid;
                else if (clampedPaid >= approved) finalStatus = PaymentStatus.Paid;
                else finalStatus = PaymentStatus.InProgress;
            }

            // مانده
            var remaining = approved > 0 ? Math.Max(approved - paidSum, 0) : 0;

            ViewBag.Payments = payments;
            ViewBag.RemainingAmount = remaining;

            var vm = new StudentListItemViewModel
            {
                Id = s.Id,
                Photo = string.IsNullOrWhiteSpace(s.PhotoPath) ? "/uploads/students/default.png" : s.PhotoPath,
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

                ApprovedSixMonthTuition = s.ApprovedSixMonthTuition,
                PaidAmountSoFar = finalPaidAmountSoFar,
                PaymentStatus = finalStatus,

                EntryDateShamsi = PersianDateConverter.ToShamsiString(s.EntryDate),
                BirthDateShamsi = PersianDateConverter.ToShamsiString(s.BirthDate)
            };

            return View(vm);
        }

        [HttpGet]
        public IActionResult Create()
        {
            var vm = new Data.VModels.StudentCreateViewModel();

            // در صورت نیاز select lists را اینجا لود کن (مثال):
            // ViewBag.Classes = new SelectList(_db.Classes.AsNoTracking().ToList(), "Id", "Name");

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Data.VModels.StudentCreateViewModel model, IFormFile? Photo)
        {
            // ✅ کمک: جمع‌آوری خطاهای ModelState برای نمایش
            string CollectModelErrors()
            {
                var errors = ModelState
                    .Where(kvp => kvp.Value?.Errors?.Count > 0)
                    .SelectMany(kvp => kvp.Value!.Errors.Select(e =>
                        $"{kvp.Key}: {e.ErrorMessage}"))
                    .ToList();

                return errors.Count == 0 ? "" : string.Join(" | ", errors);
            }

            // 1) Validate model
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

                ViewBag.Classes = new SelectList(await _db.Classes.AsNoTracking().ToListAsync(), "Id", "Name");
                return View(model);
            }

            // 2) Duplicate NationalCode check (only if provided)
            var nationalCode = (model.NationalCode ?? "").Trim();
            if (!string.IsNullOrWhiteSpace(nationalCode))
            {
                var existingStudent = await _db.Students
                    .AsNoTracking()
                    .AnyAsync(s => s.NationalCode == nationalCode);

                if (existingStudent)
                {
                    TempData["NotifyJson"] = JsonSerializer.Serialize(
                        new { type = "error", message = "کد ملی وارد شده قبلاً ثبت شده است. لطفاً کد ملی صحیح وارد کنید." });

                    ViewBag.Classes = new SelectList(await _db.Classes.AsNoTracking().ToListAsync(), "Id", "Name");
                    return View(model);
                }
            }

            // 3) Parse shamsi dates
            DateTime? birthDate = null;
            DateTime? entryDate = null;

            if (!string.IsNullOrWhiteSpace(model.BirthDateShamsi))
            {
                if (!PersianDateConverter.TryParseShamsiToDate(model.BirthDateShamsi.Trim(), out var bd))
                    ModelState.AddModelError(nameof(model.BirthDateShamsi), "فرمت تاریخ تولد نامعتبر است");
                else
                    birthDate = bd;
            }

            if (!string.IsNullOrWhiteSpace(model.EntryDateShamsi))
            {
                if (!PersianDateConverter.TryParseShamsiToDate(model.EntryDateShamsi.Trim(), out var ed))
                    ModelState.AddModelError(nameof(model.EntryDateShamsi), "فرمت تاریخ ورود نامعتبر است");
                else
                    entryDate = ed;
            }

            if (!ModelState.IsValid)
            {
                var details = CollectModelErrors();

                TempData["NotifyJson"] = JsonSerializer.Serialize(new
                {
                    type = "error",
                    message = string.IsNullOrWhiteSpace(details) ? "فرم شامل خطا است." : $"فرم شامل خطا است: {details}"
                });

                ViewBag.Classes = new SelectList(await _db.Classes.AsNoTracking().ToListAsync(), "Id", "Name");
                return View(model);
            }

            // 4) Validate tuition/payment rules (InitialPaymentAmount)
            var approved = model.ApprovedSixMonthTuition ?? 0m;
            var initialPayment = model.InitialPaymentAmount ?? 0m;

            if (approved < 0)
                ModelState.AddModelError(nameof(model.ApprovedSixMonthTuition), "مبلغ شهریه نمی‌تواند منفی باشد.");

            if (initialPayment < 0)
                ModelState.AddModelError(nameof(model.InitialPaymentAmount), "مبلغ پرداخت اولیه نمی‌تواند منفی باشد.");

            if (approved > 0 && initialPayment > approved)
                ModelState.AddModelError(nameof(model.InitialPaymentAmount), "مبلغ پرداخت اولیه نمی‌تواند بیشتر از شهریه مصوب باشد.");

            if (!ModelState.IsValid)
            {
                var details = CollectModelErrors();

                TempData["NotifyJson"] = JsonSerializer.Serialize(new
                {
                    type = "error",
                    message = string.IsNullOrWhiteSpace(details) ? "فرم شامل خطا است." : $"فرم شامل خطا است: {details}"
                });

                ViewBag.Classes = new SelectList(await _db.Classes.AsNoTracking().ToListAsync(), "Id", "Name");
                return View(model);
            }

            // 5) Photo upload (same as your code)
            string photoPath = "/uploads/students/default.png";

            if (Photo != null && Photo.Length > 0)
            {
                var ext = Path.GetExtension(Photo.FileName).ToLowerInvariant();
                var allowedExt = new[] { ".jpg", ".jpeg", ".png", ".webp" };

                if (!allowedExt.Contains(ext))
                {
                    TempData["NotifyJson"] = JsonSerializer.Serialize(
                        new { type = "error", message = "فرمت تصویر مجاز نیست." });

                    ViewBag.Classes = new SelectList(await _db.Classes.AsNoTracking().ToListAsync(), "Id", "Name");
                    return View(model);
                }

                var uploads = Path.Combine(_env.WebRootPath!, "uploads", "students");
                Directory.CreateDirectory(uploads);

                var fileName = $"{Guid.NewGuid()}{ext}";
                var filePath = Path.Combine(uploads, fileName);

                await using var fs = new FileStream(filePath, FileMode.Create);
                await Photo.CopyToAsync(fs);

                photoPath = $"/uploads/students/{fileName}";
            }

            // 6) Create student + optional initial payment in one transaction
            await using var tx = await _db.Database.BeginTransactionAsync();
            try
            {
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
                    OwnershipStatus = model.OwnershipStatus ?? OwnershipStatus.Owner,
                    StudentPhone = model.StudentPhone,
                    FatherPhone = model.FatherPhone,
                    MotherPhone = model.MotherPhone,
                    IsParentInEitaa = model.IsParentInEitaa,
                    FatherJob = model.FatherJob,
                    MotherJob = model.MotherJob,
                    LastAverageScore = model.LastAverageScore,
                    LastAverageDescription = model.LastAverageDescription,

                    ApprovedSixMonthTuition = model.ApprovedSixMonthTuition,

                    WorkgroupName = model.WorkgroupName,
                    ConsentForm = model.ConsentForm,
                    StudentInterviewForm = model.StudentInterviewForm,
                    ParentInterviewForm = model.ParentInterviewForm,
                    TalentTest = model.TalentTest,
                    PsychologyForm = model.PsychologyForm,
                    IQTest = model.IQTest,
                    WarkTest = model.WarkTest,

                    ClassId = model.ClassId,
                    IsActive = model.IsActive,
                };

                _db.Students.Add(student);
                await _db.SaveChangesAsync();

                if (model.InitialPaymentAmount.HasValue && model.InitialPaymentAmount.Value > 0)
                {
                    var payment = new StudentPayment
                    {
                        StudentId = student.Id,
                        Amount = model.InitialPaymentAmount.Value,
                        PaidAt = DateTime.Now,
                        Note = "پرداخت اولیه هنگام ثبت دانش‌آموز"
                    };

                    _db.Set<StudentPayment>().Add(payment);
                    await _db.SaveChangesAsync();
                }

                await tx.CommitAsync();

                TempData["NotifyJson"] = JsonSerializer.Serialize(
                    new { type = "success", message = "اطلاعات دانش‌آموز جدید با موفقیت ثبت شد." });

                return RedirectToAction(nameof(Index));
            }
            catch (Exception ex)
            {
                await tx.RollbackAsync();

                // ✅ مهم: متن خطا + inner exception برای پیدا کردن علت اصلی
                var msg = ex.Message;
                if (ex.InnerException != null)
                    msg += " | INNER: " + ex.InnerException.Message;

                TempData["NotifyJson"] = JsonSerializer.Serialize(new
                {
                    type = "error",
                    message = "خطا در ثبت اطلاعات: " + msg
                });

                ViewBag.Classes = new SelectList(await _db.Classes.AsNoTracking().ToListAsync(), "Id", "Name");
                return View(model);
            }
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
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

            var paidSum = await _db.StudentPayments
                .AsNoTracking()
                .Where(p => p.StudentId == id)
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;

            var approved = s.ApprovedSixMonthTuition ?? 0m;

            var status =
                approved <= 0 ? PaymentStatus.Unpaid :
                paidSum <= 0 ? PaymentStatus.Unpaid :
                paidSum >= approved ? PaymentStatus.Paid :
                PaymentStatus.InProgress;

            // تاریخ‌ها -> اجزای شمسی
            (int? by, int? bm, int? bd) = (null, null, null);
            if (s.BirthDate.HasValue)
            {
                var sh = PersianDateConverter.ToShamsiString(s.BirthDate);
                if (!string.IsNullOrWhiteSpace(sh))
                {
                    var parts = sh.Split('/');
                    if (parts.Length >= 3 &&
                        int.TryParse(parts[0], out var _by) &&
                        int.TryParse(parts[1], out var _bm) &&
                        int.TryParse(parts[2], out var _bd))
                        (by, bm, bd) = (_by, _bm, _bd);
                }
            }

            (int? ey, int? em, int? ed) = (null, null, null);
            if (s.EntryDate.HasValue)
            {
                var sh = PersianDateConverter.ToShamsiString(s.EntryDate);
                if (!string.IsNullOrWhiteSpace(sh))
                {
                    var parts = sh.Split('/');
                    if (parts.Length >= 3 &&
                        int.TryParse(parts[0], out var _ey) &&
                        int.TryParse(parts[1], out var _em) &&
                        int.TryParse(parts[2], out var _ed))
                        (ey, em, ed) = (_ey, _em, _ed);
                }
            }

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

                RowVersion = s.RowVersion != null ? Convert.ToBase64String(s.RowVersion) : null,

                ApprovedSixMonthTuition = s.ApprovedSixMonthTuition,
                PaidAmountSoFar = paidSum,
                PaymentStatus = status,

                BirthYear = by,
                BirthMonth = bm,
                BirthDay = bd,
                EntryYear = ey,
                EntryMonth = em,
                EntryDay = ed
            };

            ViewBag.Classes = new SelectList(await _db.Classes.AsNoTracking().ToListAsync(), "Id", "Name");
            return View("Edit", vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(StudentEditViewModel model)
        {
            // یک تابع کمکی برای وقتی می‌خوای View را برگردانی و همه چیز درست باشد
            async Task<IActionResult> ReturnWithModelAsync(string errorMessage = "")
            {
                if (!string.IsNullOrWhiteSpace(errorMessage))
                    TempData["ErrorMessage"] = errorMessage;

                // محاسبه‌های پرداخت را دوباره پر کن (برای درست بودن View)
                var paidSum = await _db.StudentPayments
                    .AsNoTracking()
                    .Where(p => p.StudentId == model.Id)
                    .SumAsync(p => (decimal?)p.Amount) ?? 0m;

                var approved = model.ApprovedSixMonthTuition ?? 0m;

                model.PaidAmountSoFar = paidSum;
                model.PaymentStatus =
                    approved <= 0 ? PaymentStatus.Unpaid :
                    paidSum <= 0 ? PaymentStatus.Unpaid :
                    paidSum >= approved ? PaymentStatus.Paid :
                    PaymentStatus.InProgress;

                ViewBag.Classes = new SelectList(await _db.Classes.AsNoTracking().ToListAsync(), "Id", "Name");
                return View("Edit", model);
            }

            if (!ModelState.IsValid)
                return await ReturnWithModelAsync("فرم معتبر نیست. لطفاً مقادیر را بررسی کنید.");

            var item = await _db.Students
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(s => s.Id == model.Id);

            if (item == null)
            {
                TempData["ErrorMessage"] = "دانش‌آموز یافت نشد.";
                return RedirectToAction(nameof(Index));
            }

            // Concurrency
            if (!string.IsNullOrEmpty(model.RowVersion))
            {
                var original = Convert.FromBase64String(model.RowVersion);
                _db.Entry(item).Property("RowVersion").OriginalValue = original;
            }

            // ✅ Validate dates safely
            DateTime? birthDate = null;
            DateTime? entryDate = null;

            if (model.BirthYear.HasValue || model.BirthMonth.HasValue || model.BirthDay.HasValue)
            {
                var sh = $"{model.BirthYear}/{model.BirthMonth}/{model.BirthDay}";
                if (!PersianDateConverter.TryParseShamsiToDate(sh, out var bd))
                {
                    ModelState.AddModelError(nameof(model.BirthDateShamsi), "تاریخ تولد نامعتبر است.");
                    return await ReturnWithModelAsync();
                }
                birthDate = bd;
            }

            if (model.EntryYear.HasValue || model.EntryMonth.HasValue || model.EntryDay.HasValue)
            {
                var sh = $"{model.EntryYear}/{model.EntryMonth}/{model.EntryDay}";
                if (!PersianDateConverter.TryParseShamsiToDate(sh, out var ed))
                {
                    ModelState.AddModelError(nameof(model.EntryDateShamsi), "تاریخ ورود نامعتبر است.");
                    return await ReturnWithModelAsync();
                }
                entryDate = ed;
            }

            // ✅ Photo
            if (model.Photo != null && model.Photo.Length > 0)
            {
                var ext = Path.GetExtension(model.Photo.FileName).ToLowerInvariant();
                var allowed = new[] { ".jpg", ".jpeg", ".png", ".webp" };
                if (!allowed.Contains(ext))
                {
                    ModelState.AddModelError("", "فرمت تصویر مجاز نیست.");
                    return await ReturnWithModelAsync();
                }

                var uploads = Path.Combine(_env.WebRootPath!, "uploads", "students");
                Directory.CreateDirectory(uploads);

                var fileName = $"{Guid.NewGuid()}{ext}";
                var path = Path.Combine(uploads, fileName);

                await using var fs = new FileStream(path, FileMode.Create);
                await model.Photo.CopyToAsync(fs);

                item.PhotoPath = $"/uploads/students/{fileName}";
            }

            // ✅ Map basic fields
            item.FirstName = model.FirstName;
            item.LastName = model.LastName;
            item.FatherName = model.FatherName;
            item.SchoolName = model.SchoolName;
            item.Grade = model.Grade;
            item.CoachName = model.CoachName;
            item.NationalCode = (model.NationalCode ?? "").Trim();
            item.ClassId = model.ClassId;

            item.HomeAddress = model.HomeAddress;
            item.StudentPhone = model.StudentPhone;
            item.FatherPhone = model.FatherPhone;
            item.MotherPhone = model.MotherPhone;
            item.IsParentInEitaa = model.IsParentInEitaa;
            item.FatherJob = model.FatherJob;
            item.MotherJob = model.MotherJob;
            item.LastAverageScore = model.LastAverageScore;
            item.LastAverageDescription = model.LastAverageDescription;

            item.OwnershipStatus = model.OwnershipStatus ?? OwnershipStatus.Owner;

            item.InactiveReason = model.InactiveReason;
            item.WorkgroupName = model.WorkgroupName;

            item.ConsentForm = model.ConsentForm;
            item.StudentInterviewForm = model.StudentInterviewForm;
            item.ParentInterviewForm = model.ParentInterviewForm;
            item.TalentTest = model.TalentTest;
            item.PsychologyForm = model.PsychologyForm;
            item.IQTest = model.IQTest;
            item.WarkTest = model.WarkTest;

            item.IsActive = model.IsActive;

            item.BirthDate = birthDate;
            item.EntryDate = entryDate;

            // ✅ Tuition
            item.ApprovedSixMonthTuition = model.ApprovedSixMonthTuition;
            var approved = item.ApprovedSixMonthTuition ?? 0m;

            if (approved < 0)
            {
                ModelState.AddModelError(nameof(model.ApprovedSixMonthTuition), "شهریه نمی‌تواند منفی باشد.");
                return await ReturnWithModelAsync();
            }

            // ✅ NationalCode unique among active students (because of filtered unique index)
            if (item.IsActive && !string.IsNullOrWhiteSpace(item.NationalCode))
            {
                var existsActiveSame = await _db.Students
                    .IgnoreQueryFilters()
                    .AsNoTracking()
                    .AnyAsync(x => x.Id != item.Id && x.IsActive && x.NationalCode == item.NationalCode);

                if (existsActiveSame)
                {
                    ModelState.AddModelError(nameof(model.NationalCode), "کد ملی وارد شده برای یک دانش‌آموز فعال دیگر ثبت شده است.");
                    return await ReturnWithModelAsync();
                }
            }

            // ===== Payment: SOURCE OF TRUTH = StudentPayments =====
            var paidSoFar = await _db.StudentPayments
                .Where(p => p.StudentId == item.Id)
                .SumAsync(p => (decimal?)p.Amount) ?? 0m;

            // اگر پرداخت جدید وارد شده
            if (model.NewPaymentAmount.HasValue && model.NewPaymentAmount.Value > 0)
            {
                if (approved <= 0)
                {
                    ModelState.AddModelError("", "ابتدا باید مبلغ شهریه مصوب شش‌ماهه را مشخص کنید.");
                    return await ReturnWithModelAsync();
                }

                var newPay = model.NewPaymentAmount.Value;

                if (newPay <= 0)
                {
                    ModelState.AddModelError(nameof(model.NewPaymentAmount), "مبلغ پرداخت جدید نامعتبر است.");
                    return await ReturnWithModelAsync();
                }

                var remaining = approved - paidSoFar;
                if (remaining <= 0)
                {
                    ModelState.AddModelError("", "این دانش‌آموز قبلاً تسویه کرده است.");
                    return await ReturnWithModelAsync();
                }

                if (newPay > remaining)
                {
                    ModelState.AddModelError(nameof(model.NewPaymentAmount), "مبلغ واردشده بیشتر از مانده شهریه است.");
                    return await ReturnWithModelAsync();
                }

                // ✅ transaction برای اطمینان
                await using var tx = await _db.Database.BeginTransactionAsync();
                try
                {
                    _db.StudentPayments.Add(new StudentPayment
                    {
                        StudentId = item.Id,
                        Amount = newPay,
                        PaidAt = DateTime.Now, // اگر می‌خوای استانداردتر: DateTime.UtcNow
                        Note = "پرداخت ثبت‌شده از صفحه ویرایش"
                    });

                    // paidSoFar را در حافظه آپدیت کن
                    paidSoFar += newPay;

                    // sync روی Student (اگر این دو فیلد را نگه می‌داری)
                    item.PaidAmountSoFar = approved > 0 ? paidSoFar : null;

                    if (approved <= 0 || paidSoFar <= 0) item.PaymentStatus = PaymentStatus.Unpaid;
                    else if (paidSoFar >= approved) { item.PaidAmountSoFar = approved; item.PaymentStatus = PaymentStatus.Paid; }
                    else item.PaymentStatus = PaymentStatus.InProgress;

                    await _db.SaveChangesAsync();
                    await tx.CommitAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    await tx.RollbackAsync();
                    return await ReturnWithModelAsync("این رکورد توسط کاربر دیگری تغییر کرده است. لطفاً صفحه را رفرش کنید و دوباره تلاش کنید.");
                }
                catch
                {
                    await tx.RollbackAsync();
                    return await ReturnWithModelAsync("خطا در ثبت پرداخت. لطفاً دوباره تلاش کنید.");
                }
            }
            else
            {
                // اگر پرداخت جدید نداریم، فقط sync وضعیت از روی پرداخت‌های موجود
                item.PaidAmountSoFar = approved > 0 ? paidSoFar : null;

                if (approved <= 0 || paidSoFar <= 0) item.PaymentStatus = PaymentStatus.Unpaid;
                else if (paidSoFar >= approved) { item.PaidAmountSoFar = approved; item.PaymentStatus = PaymentStatus.Paid; }
                else item.PaymentStatus = PaymentStatus.InProgress;

                try
                {
                    await _db.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    return await ReturnWithModelAsync("این رکورد توسط کاربر دیگری تغییر کرده است. لطفاً صفحه را رفرش کنید و دوباره تلاش کنید.");
                }
            }

            TempData["SuccessMessage"] = "اطلاعات دانش‌آموز با موفقیت ویرایش شد.";
            return RedirectToAction(nameof(Index));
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
            student.DeletedAt = DateTime.UtcNow;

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
                var total = await _db.Students.CountAsync();
                var inactive = await _db.Students.CountAsync(x => !x.IsActive);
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
                entryDateShamsi = PersianDateConverter.ToShamsiString(s.EntryDate),
                birthDateShamsi = PersianDateConverter.ToShamsiString(s.BirthDate)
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

                        birthDateShamsi = PersianDateConverter.ToShamsiString(s.BirthDate),
                        entryDateShamsi = PersianDateConverter.ToShamsiString(s.EntryDate),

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
                        birthDateShamsi = PersianDateConverter.ToShamsiString(s.BirthDate),
                        entryDateShamsi = PersianDateConverter.ToShamsiString(s.EntryDate),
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

    }
}
