using Attendance.Data.Conext;
using Attendance.Data.Entities;
using Attendance.Data.VModels.ArchivedSess;
using Attendance.Data.VModels.Attendances;
using Attendance.Web.Helpers;
using Attendance.Web.Hubs;
using Attendance.Web.Services.DateTimes;
using Attendance.Web.Services.Reports;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;

namespace Attendance.Web.Controllers
{
    public class AttendanceController : Controller
    {
        private readonly ApplicationDbContext _db;

        private readonly ILogger<AttendanceController> _logger;

        private readonly IHubContext<StudentsHub> _hub;

        private readonly IDateTimeService _dateTimeService;


        public AttendanceController(ApplicationDbContext db, ILogger<AttendanceController> logger, IHubContext<StudentsHub> hub, IDateTimeService dateTimeService)
        {
            _db = db;

            _logger = logger;

            _hub = hub;

            _dateTimeService = dateTimeService;
        }

        // =========================================================
        // ---------- GetSessionsStats for view total (GET) ----------
        [HttpGet]
        public async Task<IActionResult> GetSessionsStats()
        {
            var query = _db.AttendanceSessions.AsNoTracking();

            var total = await query.CountAsync();

            var active = await query.CountAsync(x => x.DeletedAt == null);
            var archived = await query.CountAsync(x => x.DeletedAt != null);

            var vm = new SessionsStatsViewModel
            {
                TotalSessions = total,
                ActiveSessions = active,
                ArchivedSessions = archived
            };

            return Json(vm);
        }

        // =========================================================
        [HttpGet]
        public async Task<IActionResult> CreateWizard()
        {
            // اگر نیاز به بارگذاری اطلاعات (مثلاً لیست پایه‌ها) هست
            //var grades = await _db.Students
            //    .AsNoTracking()
            //    .Select(s => s.Grade ?? "")
            var grades = await _db.Students
                .AsNoTracking()
                .Where(s => s.IsActive)
                .Select(s => s.Grade ?? "")
                            .Distinct()
                .OrderBy(g => g)
                .ToListAsync();

            ViewBag.Grades = new SelectList(grades);
            return View(); // View CreateWizard باید وجود داشته باشد
        }

        // =========================================================
        // ---------- GetStudentsByGrade (AJAX) ----------
        [HttpGet]
        public async Task<IActionResult> GetStudentsByGrade(string grade)
        {
            if (string.IsNullOrWhiteSpace(grade)) return BadRequest();

            var students = await _db.Students
                .Where(s => s.Grade == grade && s.IsActive)
                .Select(s => new
                {
                    id = s.Id,
                    firstName = s.FirstName,
                    lastName = s.LastName,
                    nationalCode = s.NationalCode ?? "",
                    photo = s.PhotoPath ?? "/uploads/students/default.png"
                })
                .AsNoTracking()
                .ToListAsync();

            return Json(students);
        }

        // =========================================================
        // ---------- GET - GetGrades ----------
        [HttpGet]
        public async Task<IActionResult> GetGrades()
        {
            var grades = await _db.Students
             //.Where(s => s.Grade != null && s.Grade != "")
                .Where(s =>s.IsActive && s.Grade != null && s.Grade != "")
                .Select(s => s.Grade)
                .Distinct()
                .OrderBy(g => g)
                .ToListAsync();

            return Json(grades);
        }

        // =========================================================
        // ---------- GET - GetAllStudents ----------
        [HttpGet]
        public async Task<IActionResult> GetAllStudents()
        {
            //var students = await _db.Students
            //    .OrderBy(s => s.Grade)
            var students = await _db.Students
                .Where(s => s.IsActive)
                .OrderBy(s => s.Grade)
                            .ThenBy(s => s.LastName)
                .Select(s => new
                {
                    id = s.Id,
                    firstName = s.FirstName,
                    lastName = s.LastName,
                    grade = s.Grade,
                    nationalCode = s.NationalCode,
                    photo = s.PhotoPath
                })
                .ToListAsync();

            return Json(students);
        }

        // =========================================================
        // ---------------- GET - AllSessions ----------------
        [HttpGet]
        public async Task<IActionResult> AllSessions(int page = 1, int pageSize = 5, string? search = null)
        {
            if (page < 1) page = 1;
            var allowed = new[] { 5, 10, 25, 50 };
            if (!allowed.Contains(pageSize)) pageSize = 5;

            var query = _db.AttendanceSessions.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim();
                query = query.Where(x => (x.Title ?? "").Contains(s) || (x.Location ?? "").Contains(s));
            }

            var total = await query.CountAsync();
            var totalPages = (int)Math.Ceiling(total / (double)pageSize);
            if (totalPages == 0) totalPages = 1;
            if (page > totalPages) page = totalPages;

            var list = await query
                .OrderByDescending(x => x.Date ?? x.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Include(s => s.Records) // برای شمارش رکوردها
                .ToListAsync();

            var vm = new SessionsIndexViewModel
            {
                Page = page,
                PageSize = pageSize,
                Total = total,
                TotalPages = totalPages,
                Search = search,
                Sessions = list.Select(x => new SessionListItemVm
                {
                    Id = x.Id,
                    Title = x.Title,
                    Date = x.Date,
                    //DateShamsi = x.Date.HasValue ? PersianDateConverter.ToShamsiString(x.Date.Value) : null,
                    DateShamsi = x.Date.HasValue ? _dateTimeService.ToPersianDate(x.Date.Value): null,
                    DeletedAt = x.DeletedAt,
                    //DeletedAtShamsi = x.DeletedAt.HasValue ? PersianDateConverter.ToShamsiString(x.DeletedAt.Value) : null,
                    DeletedAtShamsi = x.DeletedAt.HasValue? _dateTimeService.ToPersianDate(_dateTimeService.ConvertUtcToIran(DateTime.SpecifyKind(x.DeletedAt.Value,DateTimeKind.Utc))): null,
                    Location = x.Location,
                    RecordsCount = x.Records?.Count ?? 0
                }).ToList()
            };

            return View(vm); // Views/Attendance/AllSessions.cshtml
        }

        // =========================================================
        // ---------------- POST - CreateSessionAjax ----------------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateSessionAjax(
                                                                [FromForm] string title,
                                                                [FromForm] string? dateShamsi,
                                                                [FromForm] string grade,
                                                                [FromForm] string? location,
                                                                [FromForm] string? startTime,
                                                                [FromForm] string period,
                                                                [FromForm] int[]? studentIds)
        {
            if (string.IsNullOrWhiteSpace(title))
                return BadRequest(new { error = "title required" });

            if (string.IsNullOrWhiteSpace(period))
                return BadRequest(new { error = "period required" });

            if (!Enum.TryParse<SessionPeriod>(period, true, out var finalPeriod))
                return BadRequest(new { error = "بازه زمانی نامعتبر است" });

            // =====================================================
            // Validate Selected Active Students
            // Attendance-EFCore-Validation v1.0
            // =====================================================

            if (studentIds != null && studentIds.Length > 0)
            {
                var selectedIds = studentIds
                    .Distinct()
                    .ToArray();

                var activeStudentsCount = await _db.Students
                    .AsNoTracking()
                    .CountAsync(s =>
                        s.IsActive &&
                        selectedIds.Contains(s.Id));

                if (activeStudentsCount != selectedIds.Length)
                {
                    return BadRequest(new
                    {
                        error = "یک یا چند دانش‌آموز انتخاب‌شده نامعتبر یا غیرفعال هستند."
                    });
                }

                studentIds = selectedIds;
            }

            // ✅ تاریخ ایمن
            DateTime sessionDate;

            // =====================================================
            // Session Calendar Date
            // Attendance-DateTime v1.0
            // =====================================================

            if (!string.IsNullOrWhiteSpace(dateShamsi))
            {
                if (!_dateTimeService.TryParsePersianDate(
                        dateShamsi,
                        out var parsedDate))
                {
                    return BadRequest(new
                    {
                        error = "تاریخ نامعتبر است"
                    });
                }

                sessionDate = parsedDate.Date;
            }
            else
            {
                sessionDate = _dateTimeService.IranToday;
            }

            //DateTime sessionDate;

            //if (!string.IsNullOrWhiteSpace(dateShamsi))
            //{
            //    try
            //    {
            //         dateShamsi = dateShamsi
            //        .Replace('۰', '0')
            //        .Replace('۱', '1')
            //        .Replace('۲', '2')
            //        .Replace('۳', '3')
            //        .Replace('۴', '4')
            //        .Replace('۵', '5')
            //        .Replace('۶', '6')
            //        .Replace('۷', '7')
            //        .Replace('۸', '8')
            //        .Replace('۹', '9');
            //         sessionDate = PersianDateConverter.ParseShamsiToDate(dateShamsi).Date;
            //    }
            //    catch
            //    {
            //        return BadRequest(new { error = "تاریخ نامعتبر است" });
            //    }
            //}
            //else
            //{
            //    sessionDate = DateTime.UtcNow.Date;
            //}

            var session = new AttendanceSession
            {
                Title = title.Trim(),

                Date = sessionDate,

                Location = string.IsNullOrWhiteSpace(location)
                    ? null
                    : location.Trim(),

                Period = finalPeriod,

                CreatedAt = _dateTimeService.UtcNow,

                Records = new List<AttendanceRecord>() //✅ مهم
            };

            //var session = new AttendanceSession
            //        {
            //            Title = title.Trim(),
            //            Date = sessionDate,
            //            Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim(),
            //            Period = finalPeriod,
            //            CreatedAt = _dateTimeService.UtcNow,
            //            Records = new List<AttendanceRecord>() // ✅ مهم
            //        };

            // ✅ ساعت
            // =====================================================
            // Session Start Time
            // Iran Local DateTime
            // =====================================================

            if (!string.IsNullOrWhiteSpace(startTime))
            {
                startTime = _dateTimeService
                    .ToEnglishDigits(startTime)
                    .Trim();

                if (!TimeSpan.TryParse(
                        startTime,
                        CultureInfo.InvariantCulture,
                        out var ts) ||
                    ts < TimeSpan.Zero ||
                    ts >= TimeSpan.FromDays(1))
                {
                    return BadRequest(new
                    {
                        error = "فرمت ساعت نامعتبر است"
                    });
                }

                session.StartAt = sessionDate.Add(ts);
            }

            //if (!string.IsNullOrWhiteSpace(startTime))
            //{
            //    startTime = startTime
            //        .Replace('۰', '0').Replace('۱', '1').Replace('۲', '2')
            //        .Replace('۳', '3').Replace('۴', '4').Replace('۵', '5')
            //        .Replace('۶', '6').Replace('۷', '7').Replace('۸', '8')
            //        .Replace('۹', '9');

            //    // =====================================================
            //    // Session Start Time
            //    // Iran Local DateTime
            //    // =====================================================

            //    if (!string.IsNullOrWhiteSpace(startTime))
            //    {
            //        startTime = _dateTimeService
            //            .ToEnglishDigits(startTime)
            //            .Trim();

            //        if (!TimeSpan.TryParse(
            //                startTime,
            //                CultureInfo.InvariantCulture,
            //                out var ts) ||

            //            ts < TimeSpan.Zero ||

            //            ts >= TimeSpan.FromDays(1))
            //        {
            //            return BadRequest(new
            //            {
            //                error = "فرمت ساعت نامعتبر است"
            //            });
            //        }

            //        session.StartAt = sessionDate.Add(ts);
            //    }
            //}

            // ✅ grade فقط اگر واقعی است
            if (!string.IsNullOrWhiteSpace(grade) && grade != "ALL")
            {
                var cls = await _db.Classes.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.Name == grade);

                if (cls != null)
                    session.ClassId = cls.Id;
            }

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (int.TryParse(userId, out var uid))
                session.CreatedById = uid;

            if (studentIds?.Length > 0)
            {
                foreach (var sid in studentIds)
                {
                    session.Records.Add(new AttendanceRecord
                    {
                        StudentId = sid,

                        Status = AttendanceStatus.Absent,

                        CreatedAt = session.CreatedAt
                    });
                }
            }


            //if (studentIds?.Length > 0)
            //{
            //    foreach (var sid in studentIds)
            //    {
            //        session.Records.Add(new AttendanceRecord
            //        {
            //            StudentId = sid,
            //            Status = AttendanceStatus.Absent,
            //            CreatedAt = DateTime.UtcNow
            //        });
            //    }
            //}

            _db.AttendanceSessions.Add(session);
            await _db.SaveChangesAsync();

            return Json(new { id = session.Id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SaveAttendance()
        {
            _logger?.LogInformation(
                "SaveAttendance called by {User}",
                User?.Identity?.Name
            );

            // ---------------- دریافت Form ----------------
            if (!Request.HasFormContentType)
            {
                _logger?.LogWarning("SaveAttendance: no form data");
                return BadRequest(new { error = "داده‌ای از کلاینت ارسال نشده است." });
            }

            var form = Request.Form;

            // ---------------- sessionId ----------------
            if (!form.TryGetValue("sessionId", out var sidVal) ||
                !long.TryParse(sidVal.FirstOrDefault(), out var sessionId) ||
                sessionId <= 0)
            {
                _logger?.LogWarning("SaveAttendance: invalid sessionId");
                return BadRequest(new { error = "sessionId نامعتبر است." });
            }

            // ---------------- دریافت records ----------------
            var recordsValues = new List<string>();

            if (form.TryGetValue("records[]", out var arr1) && arr1.Count > 0)
            {
                recordsValues.AddRange(arr1.ToArray());
            }
            else if (form.TryGetValue("records", out var arr2) && arr2.Count > 0)
            {
                if (arr2.Count == 1 && arr2[0].TrimStart().StartsWith("["))
                    recordsValues.Add(arr2[0]);
                else
                    recordsValues.AddRange(arr2.ToArray());
            }
            else
            {
                foreach (var key in form.Keys)
                {
                    if (key.StartsWith("records", StringComparison.OrdinalIgnoreCase))
                        recordsValues.AddRange(form[key].ToArray());
                }
            }

            if (!recordsValues.Any())
            {
                _logger?.LogWarning("SaveAttendance: no records payload");
                return BadRequest(new { error = "هیچ رکوردی ارسال نشده است." });
            }

            // ---------------- Deserialize ----------------
            List<RecordDto> payload;
            try
            {
                if (recordsValues.Count == 1 &&
                    recordsValues[0].TrimStart().StartsWith("["))
                {
                    payload =
                        System.Text.Json.JsonSerializer.Deserialize<List<RecordDto>>(
                            recordsValues[0],
                            new System.Text.Json.JsonSerializerOptions
                            {
                                PropertyNameCaseInsensitive = true
                            }
                        ) ?? new List<RecordDto>();
                }
                else
                {
                    payload = new List<RecordDto>();

                    foreach (var rv in recordsValues)
                    {
                        if (string.IsNullOrWhiteSpace(rv))
                            continue;

                        var dto =
                            System.Text.Json.JsonSerializer.Deserialize<RecordDto>(
                                rv,
                                new System.Text.Json.JsonSerializerOptions
                                {
                                    PropertyNameCaseInsensitive = true
                                }
                            );

                        if (dto != null)
                            payload.Add(dto);
                    }
                }
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "SaveAttendance: invalid JSON payload");
                return BadRequest(new { error = "فرمت رکوردها نامعتبر است." });
            }

            // ---------------- دریافت Session ----------------
            var session =
                await _db.AttendanceSessions
                         .Include(s => s.Records)
                         .FirstOrDefaultAsync(s => s.Id == sessionId);

            if (session == null)
            {
                _logger?.LogWarning(
                    "SaveAttendance: session not found id={SessionId}",
                    sessionId
                );
                return NotFound(new { error = "جلسه پیدا نشد." });
            }

            // ---------------- ذخیره ----------------
            try
            {
                // =====================================================
                // Validate Attendance Records Before Save
                // Attendance-EFCore-Validation v1.0
                // =====================================================

                // 1. Validate Empty Payload
                if (payload.Count == 0 || payload.Any(dto => dto == null))
                {
                    _logger?.LogWarning(
                        "SaveAttendance: empty or invalid payload. SessionId={SessionId}",
                        sessionId
                    );

                    return BadRequest(new
                    {
                        error = "هیچ رکورد معتبری برای ذخیره ارسال نشده است."
                    });
                }

                // 2. Validate Existing Attendance Records
                var existingRecordIds = session.Records
                    .Select(r => r.Id)
                    .ToHashSet();

                var hasInvalidRecord = payload.Any(dto =>
                    dto.recordId.HasValue &&
                    !existingRecordIds.Contains(dto.recordId.Value));

                if (hasInvalidRecord)
                {
                    _logger?.LogWarning(
                        "SaveAttendance: invalid attendance record. SessionId={SessionId}",
                        sessionId
                    );

                    return BadRequest(new
                    {
                        error = "یک یا چند رکورد حضور و غیاب متعلق به این جلسه نیستند."
                    });
                }

                // 3. Retrieve Student IDs For New Records Only
                var newStudentIds = payload
                    .Where(dto => !dto.recordId.HasValue)
                    .Select(dto => dto.studentId)
                    .Distinct()
                    .ToArray();

                // 4. Validate Selected Active Students
                if (newStudentIds.Length > 0)
                {
                    var activeStudentsCount = await _db.Students
                        .AsNoTracking()
                        .CountAsync(s =>
                            s.IsActive &&
                            newStudentIds.Contains(s.Id));

                    if (activeStudentsCount != newStudentIds.Length)
                    {
                        _logger?.LogWarning(
                            "SaveAttendance: invalid or inactive student. SessionId={SessionId}",
                            sessionId
                        );

                        return BadRequest(new
                        {
                            error = "امکان ثبت رکورد جدید برای دانش‌آموز نامعتبر یا غیرفعال وجود ندارد."
                        });
                    }
                }

                // =====================================================
                // Existing Attendance Save Process
                // =====================================================

                foreach (var dto in payload)
                {
                    AttendanceStatus finalStatus;
                    int? finalLateMinutes = null;

                    // ---------- وضعیت ----------
                    if (dto.status.HasValue &&
                        Enum.IsDefined(typeof(AttendanceStatus), (byte)dto.status.Value))
                    {
                        finalStatus = (AttendanceStatus)dto.status.Value;

                        // ⭐ فقط اگر واقعاً Late باشد، مقدار تأخیر ذخیره می‌شود
                        if (finalStatus == AttendanceStatus.Late)
                        {
                            finalLateMinutes = dto.lateMinutes;
                        }
                    }
                    else
                    {
                        // وضعیت انتخاب نشده یا نامعتبر
                        finalStatus = AttendanceStatus.Present;
                        finalLateMinutes = null;
                    }

                    // ---------- Update / Insert ----------
                    if (dto.recordId.HasValue)
                    {
                        var rec =
                            session.Records.FirstOrDefault(
                                r => r.Id == dto.recordId.Value
                            );

                        if (rec != null)
                        {
                            rec.Status = finalStatus;
                            rec.Note = dto.note;
                            rec.LateMinutes = finalLateMinutes;
                        }
                    }
                    else
                    {
                        session.Records.Add(
                            new AttendanceRecord
                            {
                                StudentId = dto.studentId,
                                Status = finalStatus,
                                Note = dto.note,
                                LateMinutes = finalLateMinutes,
                                CreatedAt = _dateTimeService.UtcNow
                            }
                        );
                    }
                }

                await _db.SaveChangesAsync();

                return Ok(new { message = "حضور/غیاب ذخیره شد" });
            }
            catch (DbUpdateException dex)
            {
                _logger?.LogError(dex, "SaveAttendance: db error");
                return StatusCode(500, new { error = "خطا در ذخیره‌سازی" });
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "SaveAttendance: unexpected error");
                return StatusCode(500, new { error = "خطای غیرمنتظره", message = ex.Message });
            }
        }

        public class RecordDto
        {
            public int? recordId { get; set; }
            public int studentId { get; set; }
            public int? status { get; set; } // در زمانی که کاربر گزینه ای رو انتخاب نکرده باشد میبایست به صورت پیش فرض قرارگیرد
            public string? note { get; set; }
            public int? lateMinutes { get; set; }
        }

        // =========================================================
        // ---------------- CreateSession ----------------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateSession(
                                            [FromForm] string title,
                                            [FromForm] string dateShamsi,
                                            [FromForm] string grade,
                                            [FromForm] string period,          // ✅ اضافه شد
                                            [FromForm] string? startTime,
                                            [FromForm] string? location,
                                            [FromForm] int[]? studentIds)
        {
            var result = await CreateSessionAjax(
                title,
                dateShamsi,
                grade,
                location,
                startTime,
                period,        // ✅ ارسال period
                studentIds
            ) as JsonResult;

            if (result == null)
                return RedirectToAction("CreateWizard");

            dynamic data = result.Value;
            if (data != null && data.id != null)
            {
                return RedirectToAction(nameof(SessionDetails), new { id = (long)data.id });
            }

            return RedirectToAction("CreateWizard");
        }

        [HttpGet]
        public async Task<IActionResult> SessionDetails(long id)
        {
            _logger?.LogInformation("SessionDetails called (diagnostic) for id={Id} by {User}", id, User?.Identity?.Name);

            // 1) بارگذاری شیء جلسه (بدون Include برای جلوگیری از مشکلات mapping)
            var session = await _db.AttendanceSessions
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == id);

            if (session == null)
            {
                _logger?.LogWarning("SessionDetails: session not found id={Id}", id);
                return NotFound();
            }

            // 2) بارگذاری صریح رکوردها از جدول AttendanceRecords
            var records = await _db.AttendanceRecords
                .AsNoTracking()
                .Where(r => r.SessionId == id)
                .Include(r => r.Student)
                .OrderBy(r => r.Student != null ? r.Student.LastName : "") // مرتب‌سازی اختیاری
                .ToListAsync();

            _logger?.LogInformation("SessionDetails: loaded {Count} records for session {Id}", records.Count, id);

            // 3) مطمئن شو session.Records قابل مقداردهی است (در مدل باید ICollection باشد)
            session.Records = records;

            return View(session);
        }


        // =============================================================
        // Download Session Attendance PDF
        // Attendance-PDF v1.0
        // =============================================================

        [Authorize]
        [HttpGet]
        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public async Task<IActionResult> DownloadSessionPdf(long id, [FromServices] ISessionPdfService pdfService, CancellationToken cancellationToken)
        {
            // =========================================================
            // 1. Validate Session ID
            // =========================================================

            if (id <= 0)
            {
                return BadRequest(
                    "شناسه جلسه نامعتبر است.");
            }

            try
            {
                // =====================================================
                // 2. Load Session Information
                // =====================================================

                var session = await _db.AttendanceSessions
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        x => x.Id == id,
                        cancellationToken);

                if (session == null)
                {
                    return NotFound(
                        "جلسه موردنظر یافت نشد.");
                }


                // =====================================================
                // 3. Load Attendance Records and Students
                // =====================================================

                var records = await _db.AttendanceRecords
                    .AsNoTracking()
                    .Where(x => x.SessionId == id)
                    .Include(x => x.Student)
                    .OrderBy(x => x.Student.LastName)
                    .ThenBy(x => x.Student.FirstName)
                    .ToListAsync(cancellationToken);

                session.Records = records;


                // =====================================================
                // 4. Check Request Cancellation
                // =====================================================

                cancellationToken.ThrowIfCancellationRequested();


                // =====================================================
                // 5. Generate PDF File
                // =====================================================

                var pdfBytes = pdfService.GeneratePdf(session);

                if (pdfBytes == null || pdfBytes.Length == 0)
                {
                    _logger.LogError(
                        "Generated PDF is empty for session {SessionId}.",
                        id);

                    return StatusCode(
                        StatusCodes.Status500InternalServerError,
                        "امکان تولید فایل گزارش وجود ندارد.");
                }


                // =====================================================
                // 6. Generate Safe File Name
                // =====================================================

                var fileName = pdfService.GetFileName(session);


                // =====================================================
                // 7. Return PDF Download
                // =====================================================

                return File(
                    pdfBytes,
                    "application/pdf",
                    fileName);
            }

            catch (OperationCanceledException)
                when (cancellationToken.IsCancellationRequested)
            {
                throw;
            }

            catch (Exception exception)
            {
                _logger.LogError(
                    exception,
                    "Error generating attendance PDF for session {SessionId}.",
                    id);

                return StatusCode(
                    StatusCodes.Status500InternalServerError,
                    "خطایی در فرآیند تولید گزارش جلسه رخ داده است.");
            }
        }

        // =========================================================
        // ---------------- Archive / Unarchive (AJAX) ----------------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ArchiveSessionAjax([FromForm] long id)
        {
            if (id <= 0) return BadRequest(new { error = "شناسه نامعتبر است." });

            try
            {
                var session = await _db.AttendanceSessions.FirstOrDefaultAsync(s => s.Id == id);
                if (session == null) return NotFound(new { error = "جلسه پیدا نشد." });

                if (session.DeletedAt.HasValue)
                {
                    // already archived
                    return BadRequest(new { error = "جلسه از قبل بایگانی شده است." });
                }

                // set DeletedAt / DeletedById (از claim تلاش کن id عددی بگیری)
                session.DeletedAt = _dateTimeService.UtcNow;
                var userIdClaim = User?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!string.IsNullOrEmpty(userIdClaim) && int.TryParse(userIdClaim, out var parsedId))
                    session.DeletedById = parsedId;
                else
                    session.DeletedById = null;

                await _db.SaveChangesAsync();

                _logger?.LogInformation("Attendance session {SessionId} archived by {User}", id, User?.Identity?.Name);
                return Json(new { ok = true, message = "جلسه بایگانی شد." });
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error archiving session {SessionId}", id);
                return StatusCode(500, new { error = "خطا در بایگانی جلسه." });
            }
        }

        // =========================================================
        // POST - Hard Delete Attendance Session
        // حذف دائمی جلسه و رکوردهای حضور و غیاب مرتبط
        // =========================================================

        [HttpPost]
        //[Authorize(Roles = "Admin,Developer")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> HardDeleteSession([FromForm] long id)
        {
            // -----------------------------------------
            // 1. Validate Session ID
            // -----------------------------------------
            if (id <= 0)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "شناسه جلسه نامعتبر است."
                });
            }

            // -----------------------------------------
            // 2. Start Database Transaction
            // -----------------------------------------
            await using var transaction =
                await _db.Database.BeginTransactionAsync();

            try
            {
                // -----------------------------------------
                // 3. Find Session
                // -----------------------------------------
                var session = await _db.AttendanceSessions
                    .FirstOrDefaultAsync(s => s.Id == id);

                if (session == null)
                {
                    return NotFound(new
                    {
                        success = false,
                        message = "جلسه موردنظر یافت نشد یا قبلاً حذف شده است."
                    });
                }

                // -----------------------------------------
                // 4. Save Session Information For Logging
                // -----------------------------------------
                var sessionTitle = session.Title ?? "بدون عنوان";

                // -----------------------------------------
                // 5. Delete Related Attendance Records
                // -----------------------------------------
                var deletedRecordsCount = await _db.AttendanceRecords
                    .Where(r => r.SessionId == id)
                    .ExecuteDeleteAsync();

                // -----------------------------------------
                // 6. Delete Attendance Session
                // -----------------------------------------
                _db.AttendanceSessions.Remove(session);

                await _db.SaveChangesAsync();

                // -----------------------------------------
                // 7. Commit Transaction
                // -----------------------------------------
                await transaction.CommitAsync();

                // -----------------------------------------
                // 8. Log Successful Deletion
                // -----------------------------------------
                _logger.LogWarning(
                    "Attendance session permanently deleted. " +
                    "SessionId: {SessionId}, " +
                    "Title: {SessionTitle}, " +
                    "DeletedRecords: {DeletedRecords}, " +
                    "DeletedBy: {User}",
                    id,
                    sessionTitle,
                    deletedRecordsCount,
                    User?.Identity?.Name ?? "Unknown"
                );

                // -----------------------------------------
                // 9. JSON Response
                // -----------------------------------------
                return Ok(new
                {
                    success = true,
                    message = "جلسه و اطلاعات حضور و غیاب مرتبط با موفقیت حذف شدند.",
                    sessionId = id,
                    deletedRecords = deletedRecordsCount
                });
            }
            catch (Exception ex)
            {
                // -----------------------------------------
                // Rollback Database Changes
                // -----------------------------------------
                try
                {
                    await transaction.RollbackAsync();
                }
                catch (Exception rollbackEx)
                {
                    _logger.LogError(
                        rollbackEx,
                        "Rollback failed for AttendanceSession {SessionId}",
                        id
                    );
                }

                // -----------------------------------------
                // Error Logging
                // -----------------------------------------
                _logger.LogError(
                    ex,
                    "Error permanently deleting AttendanceSession {SessionId}",
                    id
                );

                return StatusCode(500, new
                {
                    success = false,
                    message = "خطا در حذف دائمی جلسه. هیچ حذف موفقی تأیید نشده است؛ وضعیت دیتابیس را بررسی کنید."
                });
            }
        }

        // =========================================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UnarchiveSessionAjax([FromForm] long id)
        {
            if (id <= 0) return BadRequest(new { error = "شناسه نامعتبر است." });

            try
            {
                var session = await _db.AttendanceSessions.FirstOrDefaultAsync(s => s.Id == id);
                if (session == null) return NotFound(new { error = "جلسه پیدا نشد." });

                if (!session.DeletedAt.HasValue)
                {
                    return BadRequest(new { error = "جلسه در حالت بایگانی نیست." });
                }

                session.DeletedAt = null;
                session.DeletedById = null;
                await _db.SaveChangesAsync();

                _logger?.LogInformation("Attendance session {SessionId} unarchived by {User}", id, User?.Identity?.Name);
                return Json(new { ok = true, message = "جلسه از بایگانی خارج شد." });
            }
            catch (Exception ex)
            {
                _logger?.LogError(ex, "Error unarchiving session {SessionId}", id);
                return StatusCode(500, new { error = "خطا در بازگردانی جلسه." });
            }
        }

        // =========================================================
        // ---------------- Archived list (View) ----------------
        [HttpGet]
        public async Task<IActionResult> ArchivedSessions(string? search = null, int page = 1, int pageSize = 20)
        {
            // filter sessions that have DeletedAt not null (آرشیو شده)
            var q = _db.AttendanceSessions.AsNoTracking().Where(s => s.DeletedAt != null);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim();
                q = q.Where(x => (x.Title ?? "").Contains(s) || (x.Location ?? "").Contains(s));
            }

            var total = await q.CountAsync();
            var items = await q.OrderByDescending(x => x.DeletedAt)
                               .Skip((page - 1) * pageSize)
                               .Take(pageSize)
                               .ToListAsync();

            // lightweight VM for view (you can expand)
            var vm = new ArchivedSessionsViewModel
            {
                Sessions = items,
                Page = page,
                PageSize = pageSize,
                Total = total,
                Search = search
            };

            return View(vm);
        }

        // =========================================================
        // ----------  POST RestoreSession ----------
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RestoreSession([FromForm] long id)
        {
            var s = await _db.AttendanceSessions.FindAsync(id);
            if (s == null) return NotFound(new { error = "جلسه پیدا نشد." });
            s.DeletedAt = null;
            s.DeletedById = null;
            await _db.SaveChangesAsync();
            return Ok(new { message = "جلسه بازیابی شد." });
        }

        [HttpGet]
        [Authorize] // یا هر چیزی که داری
        public async Task<IActionResult> StudentAttendanceReport(
            long studentId,
            string fromShamsi,
            string toShamsi)
        {
            // اگر درخواست از fetch/AJAX است => JSON
            var wantsJson =
                Request.Headers["X-Requested-With"] == "XMLHttpRequest" ||
                (Request.Headers["Accept"].ToString()?.Contains("application/json") ?? false);

            if (studentId <= 0)
            {
                if (wantsJson)
                    return BadRequest(new
                    {
                        ok = false,
                        message = "دانش‌آموز انتخاب نشده است."
                    });

                TempData["NotifyType"] = "error";
                TempData["NotifyMessage"] = "دانش‌آموز انتخاب نشده است.";

                return RedirectToAction("AllSessions");
            }

            if (!_dateTimeService.TryParsePersianDate(
                    fromShamsi, out var fromDate) ||

                !_dateTimeService.TryParsePersianDate(
                    toShamsi, out var toDate))

            //if (!PersianDateConverter.TryParseShamsiToDate(fromShamsi, out var fromDate) ||
            //    !PersianDateConverter.TryParseShamsiToDate(toShamsi, out var toDate))
            {
                if (wantsJson)
                    return BadRequest(new
                    {
                        ok = false,
                        message = "فرمت تاریخ نامعتبر است."
                    });

                TempData["NotifyType"] = "error";
                TempData["NotifyMessage"] = "فرمت تاریخ نامعتبر است.";

                return RedirectToAction("AllSessions");
            }

            // =========================================
            // تنظیم ابتدا و انتهای بازه زمانی
            // =========================================
            //var fromStart = fromDate.Date;
            //var toEnd = toDate.Date.AddDays(1).AddTicks(-1);

            var fromStart = fromDate.Date;

            var toEnd = toDate.Date == DateTime.MaxValue.Date
                ? DateTime.MaxValue
                : toDate.Date.AddDays(1).AddTicks(-1);

            if (toEnd < fromStart)
            {
                if (wantsJson)
                    return BadRequest(new
                    {
                        ok = false,
                        message = "تاریخ پایان نباید قبل از تاریخ شروع باشد."
                    });

                TempData["NotifyType"] = "error";
                TempData["NotifyMessage"] = "تاریخ پایان نباید قبل از تاریخ شروع باشد.";

                return RedirectToAction("AllSessions");
            }

            // =========================================
            // دریافت اطلاعات دانش‌آموز
            // =========================================
            var student = await _db.Students
                .AsNoTracking()
                .Where(s => s.Id == studentId)
                .Select(s => new
                {
                    fullName = (s.FirstName ?? "") + " " + (s.LastName ?? ""),
                    nationalCode = s.NationalCode,
                    photoSrc = s.PhotoPath
                })
                .FirstOrDefaultAsync();

            if (student == null)
            {
                if (wantsJson)
                    return NotFound(new
                    {
                        ok = false,
                        message = "دانش‌آموز یافت نشد."
                    });

                TempData["NotifyType"] = "error";
                TempData["NotifyMessage"] = "دانش‌آموز یافت نشد.";

                return RedirectToAction("AllSessions");
            }

            // =========================================
            // دریافت رکوردهای خام حضور و غیاب
            // =========================================
            //
            // نکته:
            // تبدیل Status به متن فارسی و ساخت Description
            // بعد از دریافت اطلاعات از دیتابیس انجام می‌شود.
            //
            // این کار باعث می‌شود منطق نمایشی وارد Query دیتابیس نشود.
            // =========================================
            var rawRows = await _db.AttendanceRecords
                .AsNoTracking()
                .Where(r => r.StudentId == studentId)
                .Where(r =>
                    r.Session.Date >= fromStart &&
                    r.Session.Date <= toEnd)
                .OrderBy(r => r.Session.Date)
                .ThenBy(r => r.Session.StartAt)
                .Select(r => new
                {
                    PhotoSrc = r.Student.PhotoPath,

                    FullName =
                        (r.Student.FirstName ?? "") +
                        " " +
                        (r.Student.LastName ?? ""),

                    NationalCode = r.Student.NationalCode,

                    SessionDate = r.Session.Date,

                    SessionStartAt = r.Session.StartAt,

                    Status = r.Status,

                    Note = r.Note,

                    LateMinutes = r.LateMinutes
                })
                .ToListAsync();

            // =========================================
            // ساخت خروجی نهایی گزارش
            // =========================================
            var rows = rawRows
                .Select(r =>
                {
                    // ---------------------------------
                    // 1) تبدیل وضعیت واقعی بانک اطلاعاتی
                    // به عنوان فارسی قابل نمایش
                    // ---------------------------------
                    string statusText;

                    switch (r.Status)
                    {
                        case AttendanceStatus.Present:
                            statusText = "حاضر";
                            break;

                        case AttendanceStatus.Absent:
                            statusText = "غیبت غیرموجه";
                            break;

                        case AttendanceStatus.Excused:
                            statusText = "غیبت موجه";
                            break;

                        case AttendanceStatus.Late:
                            statusText = "تأخیر";
                            break;

                        default:
                            statusText = r.Status.ToString();
                            break;
                    }

                    // ---------------------------------
                    // 2) یادداشت
                    // اولویت با مقدار واقعی ذخیره‌شده در DB
                    // ---------------------------------
                    string note;

                    if (!string.IsNullOrWhiteSpace(r.Note))
                    {
                        note = r.Note.Trim();
                    }
                    else
                    {
                        // اگر Note برای رکورد ذخیره نشده باشد،
                        // بر اساس وضعیت، متن مناسب گزارش ساخته می‌شود.
                        switch (r.Status)
                        {
                            case AttendanceStatus.Present:
                                note = "حضور در کلاس";
                                break;

                            case AttendanceStatus.Absent:
                                note = "غیبت غیرموجه";
                                break;

                            case AttendanceStatus.Excused:
                                note = "غیبت موجه";
                                break;

                            case AttendanceStatus.Late:
                                note = "تأخیر در کلاس";
                                break;

                            default:
                                note = "";
                                break;
                        }
                    }

                    // ---------------------------------
                    // 3) توضیحات
                    // ---------------------------------
                    string description = "";

                    if (r.Status == AttendanceStatus.Late)
                    {
                        if (r.LateMinutes.HasValue && r.LateMinutes.Value > 0)
                        {
                            description = $"{r.LateMinutes.Value} دقیقه تأخیر";
                        }
                        else
                        {
                            description = "مدت تأخیر ثبت نشده است";
                        }
                    }
                    else
                    {
                        // برای وضعیت‌های غیر از تأخیر،
                        // توضیح اضافی وجود ندارد.
                        description = "";
                    }

                    // ---------------------------------
                    // 4) تاریخ و ساعت جلسه
                    // فرمت نمایش:

                    // صبح 09:00 - 1405/01/26
                    // عصر 16:00 - 1405/01/26
                    // ---------------------------------
                    //var sessionDateTimeShamsi =
                    // PersianDateConverter.ToShamsiString(r.SessionDate);

                    var sessionDateTimeShamsi =_dateTimeService.ToPersianDate(r.SessionDate);

                    if (r.SessionStartAt.HasValue)
                    {
                        var sessionTime = r.SessionStartAt.Value;

                        // تعیین صبح یا عصر بر اساس ساعت جلسه
                        var dayPeriod = sessionTime.Hour < 12
                            ? "صبح"
                            : "عصر";

                        //sessionDateTimeShamsi =
                        //    $"{dayPeriod} {sessionTime:HH:mm} - {sessionDateTimeShamsi}";

                        var sessionTimeText = sessionTime.ToString(
                            "HH:mm",
                            CultureInfo.InvariantCulture);

                        sessionDateTimeShamsi =
                            $"{dayPeriod} {sessionTimeText} - {sessionDateTimeShamsi}";
                    }


                    // ---------------------------------
                    // 4) تاریخ و ساعت جلسه به صورت عادی
                    // ---------------------------------
                    //var sessionDateTimeShamsi =
                    //    PersianDateConverter.ToShamsiString(r.SessionDate);

                    //if (r.SessionStartAt.HasValue)
                    //{
                    //    sessionDateTimeShamsi +=
                    //        " " +
                    //        r.SessionStartAt.Value.ToString("HH:mm");
                    //}

                    // ---------------------------------
                    // 5) خروجی مطابق ساختار فعلی JS
                    // ---------------------------------
                    return new
                    {
                        photoSrc = r.PhotoSrc,

                        fullName = r.FullName,

                        nationalCode = r.NationalCode,

                        sessionDateTimeShamsi = sessionDateTimeShamsi,

                        statusText = statusText,

                        note = note,

                        description = description
                    };
                })
                .ToList();

            // =========================================
            // Payload نهایی
            // =========================================
            var payload = new
            {
                //generatedAt = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss"),
                generatedAt = _dateTimeService.IranNow.ToString("yyyy/MM/dd HH:mm:ss", CultureInfo.InvariantCulture),

                fromShamsi,

                toShamsi,

                student,

                items = rows
            };

            // =========================================
            // پاسخ AJAX
            // =========================================
            if (wantsJson)
            {
                return Ok(new
                {
                    ok = true,
                    payload
                });
            }

            // اگر آدرس مستقیماً در Browser باز شد
            return View(payload);
        }

        // =========================================================
        // AJAX: سرچ دانش‌آموز
        // GET: /Attendance/StudentsLookup?q=...
        // =========================================================
        [HttpGet]
        //[Authorize(Roles = "Admin,Developer")]
        public async Task<IActionResult> StudentsLookup(string? q)
        {
            q = (q ?? "").Trim();
            if (q.Length < 2)
                return Ok(new { ok = true, items = Array.Empty<object>() });

            var items = await _db.Students.AsNoTracking()
                .Where(s => s.IsActive)
                .Where(s =>
                    (s.FirstName != null && s.FirstName.Contains(q)) ||
                    (s.LastName != null && s.LastName.Contains(q)))
                .OrderBy(s => s.LastName)
                .ThenBy(s => s.FirstName)
                .Take(15)
                .Select(s => new
                {
                    id = s.Id,
                    fullName = (s.FirstName ?? "") + " " + (s.LastName ?? ""),
                    nationalCode = s.NationalCode,
                    imageUrl = s.PhotoPath // ✅ اگر نام فیلد تصویر فرق دارد همینجا اصلاح کن
                })
                .ToListAsync();

            return Ok(new { ok = true, items });
        }

        [HttpGet]
        //[Authorize(Roles = "Admin,Developer")]
        public async Task<IActionResult> GetAvailableStudentsForSession(long sessionId, string? search = null)
        {
            try
            {
                // -----------------------------------------
                // 1. Validate Session ID
                // -----------------------------------------
                if (sessionId <= 0)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "شناسه جلسه نامعتبر است."
                    });
                }

                // -----------------------------------------
                // 2. Check Existing Session
                // -----------------------------------------
                var session = await _db.AttendanceSessions
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Id == sessionId);

                if (session == null)
                {
                    return NotFound(new
                    {
                        success = false,
                        message = "جلسه موردنظر یافت نشد."
                    });
                }

                // -----------------------------------------
                // 3. Archived Session Validation
                // -----------------------------------------
                if (session.DeletedAt != null)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "امکان افزودن دانش‌آموز به جلسه بایگانی‌شده وجود ندارد."
                    });
                }

                // -----------------------------------------
                // 4. Available Students Query
                // -----------------------------------------
                var query = _db.Students
                    .AsNoTracking()
                    .Where(s => s.IsActive)
                    .Where(s =>
                        !_db.AttendanceRecords.Any(r =>
                            r.SessionId == sessionId &&
                            r.StudentId == s.Id
                        )
                    );

                // -----------------------------------------
                // 5. Search
                // -----------------------------------------
                if (!string.IsNullOrWhiteSpace(search))
                {
                    var keyword = search.Trim();

                    query = query.Where(s =>
                        (s.FirstName != null &&
                         s.FirstName.Contains(keyword)) ||

                        (s.LastName != null &&
                         s.LastName.Contains(keyword)) ||

                        (s.NationalCode != null &&
                         s.NationalCode.Contains(keyword))
                    );
                }

                // -----------------------------------------
                // 6. Retrieve Students
                // -----------------------------------------
                var students = await query
                    .OrderBy(s => s.LastName)
                    .ThenBy(s => s.FirstName)
                    .Take(50)
                    .Select(s => new
                    {
                        id = s.Id,

                        firstName = s.FirstName,

                        lastName = s.LastName,

                        fullName =
                            (s.FirstName ?? "") + " " +
                            (s.LastName ?? ""),

                        grade = s.Grade,

                        schoolName = s.SchoolName,

                        nationalCode = s.NationalCode,

                        photoPath = s.PhotoPath
                    })
                    .ToListAsync();

                // -----------------------------------------
                // 7. JSON Response
                // -----------------------------------------
                return Ok(new
                {
                    success = true,
                    sessionId = sessionId,
                    sessionTitle = session.Title,
                    students = students
                });
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    ex,
                    "Error retrieving available students for SessionId {SessionId}",
                    sessionId
                );

                return StatusCode(500, new
                {
                    success = false,
                    message = "خطا در دریافت فهرست دانش‌آموزان."
                });
            }
        }

        // =========================================================
        // POST - Add Students To Existing Attendance Session
        // افزودن دانش‌آموزان به جلسه موجود
        // =========================================================

        [HttpPost]
        //[Authorize(Roles = "Admin,Developer")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddStudentsToSession(
            [FromForm] long sessionId,
            [FromForm] int[]? studentIds)
        {
            // -----------------------------------------
            // 1. Validate Session ID
            // -----------------------------------------
            if (sessionId <= 0)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "شناسه جلسه نامعتبر است."
                });
            }

            // -----------------------------------------
            // 2. Validate Student IDs
            // -----------------------------------------
            var selectedStudentIds = (studentIds ?? Array.Empty<int>())
                .Where(id => id > 0)
                .Distinct()
                .ToList();

            if (selectedStudentIds.Count == 0)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "هیچ دانش‌آموزی انتخاب نشده است."
                });
            }

            if (selectedStudentIds.Count > 50)
            {
                return BadRequest(new
                {
                    success = false,
                    message = "در هر مرحله حداکثر ۵۰ دانش‌آموز قابل افزودن هستند."
                });
            }

            // -----------------------------------------
            // 3. Begin Transaction
            // -----------------------------------------
            await using var transaction =
                await _db.Database.BeginTransactionAsync(
                    System.Data.IsolationLevel.Serializable
                );

            try
            {
                // -----------------------------------------
                // 4. Find Existing Session
                // -----------------------------------------
                var session = await _db.AttendanceSessions
                    .FirstOrDefaultAsync(s => s.Id == sessionId);

                if (session == null)
                {
                    return NotFound(new
                    {
                        success = false,
                        message = "جلسه موردنظر یافت نشد."
                    });
                }

                // -----------------------------------------
                // 5. Archived Session Validation
                // -----------------------------------------
                if (session.DeletedAt != null)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message = "افزودن دانش‌آموز به جلسه بایگانی‌شده مجاز نیست."
                    });
                }

                // -----------------------------------------
                // 6. Retrieve Selected Active Students
                // -----------------------------------------
                var activeStudents = await _db.Students
                    .AsNoTracking()
                    .Where(s =>
                        s.IsActive &&
                        selectedStudentIds.Contains(s.Id)
                    )
                    .Select(s => new
                    {
                        s.Id,
                        s.FirstName,
                        s.LastName,
                        s.Grade,
                        s.SchoolName,
                        s.PhotoPath
                    })
                    .ToListAsync();

                // -----------------------------------------
                // 7. Validate All Selected Students
                // -----------------------------------------
                if (activeStudents.Count != selectedStudentIds.Count)
                {
                    return BadRequest(new
                    {
                        success = false,
                        message =
                            "یک یا چند دانش‌آموز انتخاب‌شده یافت نشدند یا غیرفعال هستند."
                    });
                }

                // -----------------------------------------
                // 8. Find Previously Registered Students
                // -----------------------------------------
                var existingStudentIds = await _db.AttendanceRecords
                    .AsNoTracking()
                    .Where(r =>
                        r.SessionId == sessionId &&
                        selectedStudentIds.Contains(r.StudentId)
                    )
                    .Select(r => r.StudentId)
                    .ToListAsync();

                // -----------------------------------------
                // 9. Prevent Duplicate Registration
                // -----------------------------------------
                if (existingStudentIds.Count > 0)
                {
                    return Conflict(new
                    {
                        success = false,
                        message =
                            "یک یا چند دانش‌آموز انتخاب‌شده قبلاً در این جلسه ثبت شده‌اند. فهرست را به‌روزرسانی کنید."
                    });
                }

                // -----------------------------------------
                // 10. Create New Attendance Records
                // -----------------------------------------
                var createdAt = _dateTimeService.UtcNow;

                var newRecords = selectedStudentIds
                    .Select(studentId => new AttendanceRecord
                    {
                        SessionId = sessionId,
                        StudentId = studentId,
                        Status = AttendanceStatus.Absent,
                        LateMinutes = null,
                        Note = null,
                        CreatedAt = createdAt
                    })
                    .ToList();

                // -----------------------------------------
                // 11. Insert New Records
                // -----------------------------------------
                _db.AttendanceRecords.AddRange(newRecords);

                await _db.SaveChangesAsync();

                // -----------------------------------------
                // 12. Commit Transaction
                // -----------------------------------------
                await transaction.CommitAsync();

                // -----------------------------------------
                // 13. Prepare Response
                // -----------------------------------------
                var addedStudents = newRecords
                    .Join(
                        activeStudents,
                        record => record.StudentId,
                        student => student.Id,
                        (record, student) => new
                        {
                            recordId = record.Id,

                            studentId = student.Id,

                            firstName = student.FirstName,

                            lastName = student.LastName,

                            fullName =
                                (student.FirstName ?? "") + " " +
                                (student.LastName ?? ""),

                            grade = student.Grade,

                            schoolName = student.SchoolName,

                            photoPath = student.PhotoPath,

                            status = (int)record.Status,

                            lateMinutes = record.LateMinutes,

                            note = record.Note
                        }
                    )
                    .ToList();

                // -----------------------------------------
                // 14. Logging
                // -----------------------------------------
                _logger.LogInformation(
                    "Students added to attendance session. " +
                    "SessionId: {SessionId}, " +
                    "AddedCount: {AddedCount}, " +
                    "User: {User}",
                    sessionId,
                    newRecords.Count,
                    User?.Identity?.Name ?? "Unknown"
                );

                // -----------------------------------------
                // 15. JSON Response
                // -----------------------------------------
                return Ok(new
                {
                    success = true,

                    message =
                        $"{newRecords.Count} دانش‌آموز با موفقیت به جلسه اضافه شدند.",

                    sessionId = sessionId,

                    addedCount = newRecords.Count,

                    students = addedStudents
                });
            }
            catch (Exception ex)
            {
                // -----------------------------------------
                // Rollback
                // -----------------------------------------
                try
                {
                    await transaction.RollbackAsync();
                }
                catch (Exception rollbackEx)
                {
                    _logger.LogError(
                        rollbackEx,
                        "Rollback failed while adding students to SessionId {SessionId}",
                        sessionId
                    );
                }

                // -----------------------------------------
                // Error Logging
                // -----------------------------------------
                _logger.LogError(
                    ex,
                    "Error adding students to SessionId {SessionId}",
                    sessionId
                );

                return StatusCode(500, new
                {
                    success = false,
                    message =
                        "خطا در افزودن دانش‌آموزان به جلسه. عملیات با موفقیت تأیید نشد."
                });
            }
        }
    }
}
