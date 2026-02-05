using Attendance.Data.Conext;
using Attendance.Data.Entities;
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

        public async Task<IActionResult> Index(int page = 1, int pageSize = 5, string? search = null)
        {
            if (page < 1) page = 1;
            var allowedPageSizes = new[] { 5, 10, 25, 50 };
            if (!allowedPageSizes.Contains(pageSize)) pageSize = 5;

            // پایه query (برای لیست واقعی که نمایش می‌دهی)
            var query = _db.Students.AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var q = search.Trim();
                query = query.Where(s =>
                    s.FirstName.Contains(q) ||
                    s.LastName.Contains(q) ||
                    (s.NationalCode ?? "").Contains(q)
                );
            }

            // ===== آمار واقعی از کل دیتابیس (نادیده گرفتن فیلترهای سراسری) =====
            var totalStudents = await _db.Students.IgnoreQueryFilters().CountAsync();
            var inactiveStudents = await _db.Students.IgnoreQueryFilters().CountAsync(s => !s.IsActive);
            // ActiveStudents را ست نکن؛ در ViewModel محاسبه می‌شود.

            // صفحه‌بندی برای نمایش لیست (با احترام به search)
            var totalPages = (int)Math.Ceiling(totalStudents / (double)pageSize);
            if (totalPages == 0) totalPages = 1;
            if (page > totalPages) page = totalPages;

            var pageEntities = await query
                .Include(s => s.Class)
                .OrderBy(s => s.LastName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .AsNoTracking()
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
                ClassName = s.Class != null ? s.Class.Name : "",
                PaymentStatus = s.PaymentStatus,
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

                // === new fields (جدید اضافه‌شده) ===
                HomeAddress = s.HomeAddress,
                StudentPhone = s.StudentPhone,
                FatherPhone = s.FatherPhone,
                MotherPhone = s.MotherPhone,
                IsParentInEitaa = s.IsParentInEitaa,
                FatherJob = s.FatherJob,
                MotherJob = s.MotherJob,
                PaidAmountSoFar = s.PaidAmountSoFar,
                OwnershipStatus = s.OwnershipStatus,
                LastAverageScore = s.LastAverageScore,
                LastAverageDescription = s.LastAverageDescription,
                ApprovedSixMonthTuition = s.ApprovedSixMonthTuition,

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
            {
                return PartialView("Index", vm);
            }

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
                        .Include(x => x.Class)
                        .AsNoTracking()
                        .IgnoreQueryFilters()
                        .FirstOrDefaultAsync(x => x.Id == id);

            if (s == null) return NotFound();

            var vm = new StudentListItemViewModel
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
                IsParentInEitaa = s.IsParentInEitaa,
                ClassId = s.ClassId,
                ClassName = s.Class?.Name,
                ConsentForm = (Student.FormStatus)s.ConsentForm,
                StudentInterviewForm = (Student.FormStatus)s.StudentInterviewForm,
                ParentInterviewForm = (Student.FormStatus)s.ParentInterviewForm,
                TalentTest = (Student.FormStatus)s.TalentTest,
                PsychologyForm = (Student.FormStatus)s.PsychologyForm,
                IQTest = (Student.FormStatus)s.IQTest,
                WarkTest = (Student.FormStatus)s.WarkTest,
                StudentPhone = s.StudentPhone,
                FatherPhone = s.FatherPhone,
                MotherPhone = s.MotherPhone,
                FatherJob = s.FatherJob,
                MotherJob = s.MotherJob,
                HomeAddress = s.HomeAddress,
                PaymentStatus = s.PaymentStatus,
                LastAverageScore = s.LastAverageScore,
                LastAverageDescription = s.LastAverageDescription,
                ApprovedSixMonthTuition = s.ApprovedSixMonthTuition,
                PaidAmountSoFar = s.PaidAmountSoFar,
                OwnershipStatus = s.OwnershipStatus,
                EntryDateShamsi = PersianDateConverter.ToShamsiString(s.EntryDate),
                BirthDateShamsi = PersianDateConverter.ToShamsiString(s.BirthDate)
            };

            return View(vm);
        }


    // ---------------- Create (GET) ----------------
    [HttpGet]
        public IActionResult Create()
        {
            var vm = new Data.VModels.StudentCreateViewModel();

            // در صورت نیاز select lists را اینجا لود کن (مثال):
            // ViewBag.Classes = new SelectList(_db.Classes.AsNoTracking().ToList(), "Id", "Name");

            return View(vm);
            }

        // ---------------- Create (POST) ----------------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(Data.VModels.StudentCreateViewModel model, IFormFile? Photo)
        {
            if (!ModelState.IsValid)
            {
                TempData["NotifyJson"] = JsonSerializer.Serialize(
                    new { type = "error", message = "اطلاعات وارد شده معتبر نیست. لطفاً کلیه مقادیر را بررسی کنید." });

                ViewBag.Classes = new SelectList(await _db.Classes.AsNoTracking().ToListAsync(), "Id", "Name");
                return View(model);
            }

            // ===== Check for Duplicate NationalCode =====
            var existingStudent = await _db.Students
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.NationalCode == model.NationalCode);

            if (existingStudent != null)
            {
                // ارسال پیام خطا با SweetAlert
                TempData["NotifyJson"] = JsonSerializer.Serialize(
                    new { type = "error", message = "کد ملی وارد شده قبلاً ثبت شده است. لطفاً کد ملی صحیح وارد کنید." });

                ViewBag.Classes = new SelectList(await _db.Classes.AsNoTracking().ToListAsync(), "Id", "Name");
                return View(model);
            }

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
                TempData["NotifyJson"] = JsonSerializer.Serialize(
                    new { type = "error", message = "فرم شامل خطا است." });

                ViewBag.Classes = new SelectList(await _db.Classes.AsNoTracking().ToListAsync(), "Id", "Name");
                return View(model);
            }

            // ===== Photo =====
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

            var student = new Student
            {
                FirstName = model.FirstName,
                LastName = model.LastName,
                FatherName = model.FatherName,
                SchoolName = model.SchoolName,
                Grade = model.Grade,
                CoachName = model.CoachName,
                NationalCode = model.NationalCode,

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
                PaidAmountSoFar = model.PaidAmountSoFar,

                WorkgroupName = model.WorkgroupName,
                PaymentStatus = model.PaymentStatus,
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

            TempData["NotifyJson"] = JsonSerializer.Serialize(
                new { type = "success", message = "اطلاعات دانش‌آموز جدید با موفقیت ثبت شد." });

            return RedirectToAction(nameof(Index));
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

            // تبدیل تاریخ‌های ذخیره شده به سال/ماه/روز شمسی برای پر کردن فرم
            int? birthYear = null, birthMonth = null, birthDay = null;
            if (s.BirthDate.HasValue)
            {
                var sh = PersianDateConverter.ToShamsiString(s.BirthDate);
                if (!string.IsNullOrEmpty(sh))
                {
                    var parts = sh.Split('/');
                    if (parts.Length >= 3 &&
                        int.TryParse(parts[0], out var by) &&
                        int.TryParse(parts[1], out var bm) &&
                        int.TryParse(parts[2], out var bd))
                    {
                        birthYear = by; birthMonth = bm; birthDay = bd;
                    }
                }
            }

            int? entryYear = null, entryMonth = null, entryDay = null;
            if (s.EntryDate.HasValue)
            {
                var sh = PersianDateConverter.ToShamsiString(s.EntryDate);
                if (!string.IsNullOrEmpty(sh))
                {
                    var parts = sh.Split('/');
                    if (parts.Length >= 3 &&
                        int.TryParse(parts[0], out var ey) &&
                        int.TryParse(parts[1], out var em) &&
                        int.TryParse(parts[2], out var ed))
                    {
                        entryYear = ey; entryMonth = em; entryDay = ed;
                    }
                }
            }

            if (s == null) return NotFound();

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

                // ===== شهریه و پرداخت =====
                ApprovedSixMonthTuition = s.ApprovedSixMonthTuition,
                PaidAmountSoFar = s.PaidAmountSoFar,
                PaymentStatus = s.PaymentStatus,
                // جدید: populate birth & entry Y/M/D + payment status
                BirthYear = birthYear,
                BirthMonth = birthMonth,
                BirthDay = birthDay,
                EntryYear = entryYear,
                EntryMonth = entryMonth,
                EntryDay = entryDay,
            };

            var pc = new PersianCalendar();

            // اگر در DB تاریخ تولد به صورت Nullable<DateTime> ذخیره شده
            if (s.BirthDate.HasValue)
            {
                var g = s.BirthDate.Value;
                vm.BirthYear = pc.GetYear(g);
                vm.BirthMonth = pc.GetMonth(g);
                vm.BirthDay = pc.GetDayOfMonth(g);
            }

            if (s.EntryDate.HasValue)
            {
                var ge = s.EntryDate.Value;
                vm.EntryYear = pc.GetYear(ge);
                vm.EntryMonth = pc.GetMonth(ge);
                vm.EntryDay = pc.GetDayOfMonth(ge);
            }

            // load select lists if you use them in the view
            ViewBag.Classes = new SelectList(await _db.Classes.AsNoTracking().ToListAsync(), "Id", "Name");

            return View("Edit", vm); // or "Edit" if your view file is Views/Students/Edit.cshtml
        }

        // ---------------- Edit (POST) ----------------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(StudentEditViewModel model)
        {
            if (!ModelState.IsValid)
            {
                TempData["ErrorMessage"] = "فرم معتبر نیست. لطفاً مقادیر را بررسی کنید.";
                ViewBag.Classes = new SelectList(await _db.Classes.AsNoTracking().ToListAsync(), "Id", "Name");
                return View(model);
            }

            var item = await _db.Students
                                .IgnoreQueryFilters()
                                .Include(s => s.Class)
                                .FirstOrDefaultAsync(s => s.Id == model.Id);

            if (item == null)
            {
                TempData["ErrorMessage"] = "دانش‌آموز یافت نشد.";
                return RedirectToAction(nameof(Index));
            }

            if (!string.IsNullOrEmpty(model.RowVersion))
            {
                var original = Convert.FromBase64String(model.RowVersion);
                _db.Entry(item).Property("RowVersion").OriginalValue = original;
            }

            // 📷 Photo
            if (model.Photo != null && model.Photo.Length > 0)
            {
                var ext = Path.GetExtension(model.Photo.FileName).ToLowerInvariant();
                var allowed = new[] { ".jpg", ".jpeg", ".png", ".webp" };
                if (!allowed.Contains(ext))
                {
                    TempData["ErrorMessage"] = "فرمت تصویر مجاز نیست.";
                    return RedirectToAction(nameof(Index));
                }

                var uploads = Path.Combine(_env.WebRootPath!, "uploads", "students");
                Directory.CreateDirectory(uploads);

                var fileName = $"{Guid.NewGuid()}{ext}";
                var path = Path.Combine(uploads, fileName);

                await using var fs = new FileStream(path, FileMode.Create);
                await model.Photo.CopyToAsync(fs);

                item.PhotoPath = $"/uploads/students/{fileName}";
            }

            // 🧾 Map fields
            item.FirstName = model.FirstName;
            item.LastName = model.LastName;
            item.FatherName = model.FatherName;
            item.SchoolName = model.SchoolName;
            item.Grade = model.Grade;
            item.CoachName = model.CoachName;
            item.NationalCode = model.NationalCode;
            item.ClassId = model.ClassId;

            item.HomeAddress = model.HomeAddress;
            item.OwnershipStatus = model.OwnershipStatus.Value;
            item.StudentPhone = model.StudentPhone;
            item.FatherPhone = model.FatherPhone;
            item.MotherPhone = model.MotherPhone;
            item.IsParentInEitaa = model.IsParentInEitaa;
            item.FatherJob = model.FatherJob;
            item.MotherJob = model.MotherJob;
            item.LastAverageScore = model.LastAverageScore;
            item.LastAverageDescription = model.LastAverageDescription;

            // ===== شهریه و پرداخت (مهم‌ترین بخش این مرحله) =====
            item.ApprovedSixMonthTuition = model.ApprovedSixMonthTuition;
            item.PaidAmountSoFar = model.PaidAmountSoFar;
            item.PaymentStatus = model.PaymentStatus;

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

            // 📅 Dates
            item.BirthDate = model.BirthYear.HasValue
                ? PersianDateConverter.ParseShamsiToDate($"{model.BirthYear}/{model.BirthMonth}/{model.BirthDay}")
                : null;

            item.EntryDate = model.EntryYear.HasValue
                ? PersianDateConverter.ParseShamsiToDate($"{model.EntryYear}/{model.EntryMonth}/{model.EntryDay}")
                : null;

            // 💰 Payment
            item.PaymentStatus = model.PaymentStatus;
            item.ApprovedSixMonthTuition = model.ApprovedSixMonthTuition;

            item.PaidAmountSoFar =
                model.PaymentStatus == PaymentStatus.InProgress
                ? model.PaidAmountSoFar
                : null;

            // ===== Handle new payment if allowed =====
            if (model.NewPaymentAmount.HasValue && model.NewPaymentAmount > 0)
            {
                if (model.PaymentStatus != PaymentStatus.InProgress)
                {
                    ModelState.AddModelError("", "امکان دریافت مبلغ در این وضعیت پرداخت وجود ندارد.");
                    return View("Edit", model);
                }

                var approved = item.ApprovedSixMonthTuition ?? 0;
                var paid = item.PaidAmountSoFar ?? 0;
                var remaining = approved - paid;

                if (remaining <= 0)
                {
                    ModelState.AddModelError("", "شهریه به‌طور کامل تسویه شده است.");
                    return View("Edit", model);
                }

                if (model.NewPaymentAmount > remaining)
                {
                    ModelState.AddModelError("", "مبلغ واردشده بیشتر از مانده شهریه است.");
                    return View("Edit", model);
                }

                item.PaidAmountSoFar = paid + model.NewPaymentAmount.Value;

                if (item.PaidAmountSoFar >= approved)
                {
                    item.PaymentStatus = PaymentStatus.Paid;
                }
            }

            // ===== Payment Logic (اصلاح حیاتی) =====
            if (item.ApprovedSixMonthTuition.HasValue)
            {
                var approved = item.ApprovedSixMonthTuition.Value;
                var paid = item.PaidAmountSoFar ?? 0;

                if (paid >= approved)
                {
                    item.PaidAmountSoFar = approved;
                    item.PaymentStatus = PaymentStatus.Paid;
                }
                else
                {
                    item.PaymentStatus = PaymentStatus.InProgress;
                }
            }

            await _db.SaveChangesAsync();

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

        //// ---------------- متد گزارش گیری بر اساس کد ملی دانش آموزان ----------------
        //[HttpGet]
        //public async Task<IActionResult> ReportDataByNationalCode(string nationalCode)
        //{
        //    nationalCode = (nationalCode ?? "").Trim();

        //    if (string.IsNullOrWhiteSpace(nationalCode))
        //        return BadRequest(new { ok = false, message = "کد ملی ارسال نشده است." });

        //    var s = await _db.Students
        //        .Include(x => x.Class)
        //        .AsNoTracking()
        //        .IgnoreQueryFilters()
        //        .FirstOrDefaultAsync(x => x.NationalCode == nationalCode);

        //    if (s == null)
        //        return NotFound(new { ok = false, message = "دانش‌آموزی با این کد ملی یافت نشد." });

        //    // توجه: خروجی دقیقاً دیتای گزارش است (JS آن را تبدیل به گزارش چاپی می‌کند)
        //    return Ok(new
        //    {
        //        ok = true,
        //        student = new
        //        {
        //            id = s.Id,
        //            fullName = $"{s.FirstName} {s.LastName}",
        //            status = s.IsActive ? "فعال" : "غیرفعال",
        //            birthDate = PersianDateConverter.ToShamsiString(s.BirthDate),
        //            entryDate = PersianDateConverter.ToShamsiString(s.EntryDate),
        //            grade = s.Grade,
        //            school = s.SchoolName,
        //            coach = s.CoachName,
        //            nationalCode = s.NationalCode,
        //            inactiveReason = s.InactiveReason,
        //            className = s.Class != null ? s.Class.Name : ""
        //        },
        //        tuition = new
        //        {
        //            paymentStatus = s.PaymentStatus, // عدد enum
        //            approved = s.ApprovedSixMonthTuition,
        //            paidSoFar = s.PaidAmountSoFar
        //        },
        //        extra = new
        //        {
        //            ownership = s.OwnershipStatus, // عدد enum
        //            studentPhone = s.StudentPhone,
        //            fatherPhone = s.FatherPhone,
        //            motherPhone = s.MotherPhone,
        //            fatherJob = s.FatherJob,
        //            motherJob = s.MotherJob,
        //            lastAvgScore = s.LastAverageScore,
        //            lastAvgDesc = s.LastAverageDescription,
        //            address = s.HomeAddress
        //        },
        //        social = new
        //        {
        //            eitaa = s.IsParentInEitaa ? "عضو هستند" : "عضو نیستند"
        //        },
        //        forms = new[]
        //        {
        //            new { label = "فرم تعهدنامه", value = s.ConsentForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
        //            new { label = "فرم مصاحبه دانش‌آموز", value = s.StudentInterviewForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
        //            new { label = "فرم مصاحبه والدین", value = s.ParentInterviewForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
        //            new { label = "آزمون استعدادیابی", value = s.TalentTest == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
        //            new { label = "فرم روانشناسی", value = s.PsychologyForm == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
        //            new { label = "آزمون هوش", value = s.IQTest == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
        //            new { label = "آزمون وارک", value = s.WarkTest == Student.FormStatus.Complete ? "تکمیل شده" : "تکمیل نشده" },
        //},
        //        photoSrc = string.IsNullOrWhiteSpace(s.PhotoPath) ? "/uploads/students/default.png" : s.PhotoPath
        //    });
        //}

    }

}
