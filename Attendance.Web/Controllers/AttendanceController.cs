using Attendance.Data.Conext;
using Attendance.Data.Entities;
using Attendance.Data.VModels.ArchivedSess;
using Attendance.Data.VModels.Attendances;
using Attendance.Web.Helpers;
using Attendance.Web.Hubs;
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
        private readonly IHubContext<StudentsHub> _hub; // فرض بر این است که hub با این نام وجود دارد

        public AttendanceController(ApplicationDbContext db, ILogger<AttendanceController> logger, IHubContext<StudentsHub> hub)
        {
            _db = db;
            _logger = logger;
            _hub = hub;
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
            var grades = await _db.Students
                .AsNoTracking()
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
                .Where(s => s.Grade != null && s.Grade != "")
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
            var students = await _db.Students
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
                    DateShamsi = x.Date.HasValue ? PersianDateConverter.ToShamsiString(x.Date.Value) : null,
                    DeletedAt = x.DeletedAt,
                    DeletedAtShamsi = x.DeletedAt.HasValue ? PersianDateConverter.ToShamsiString(x.DeletedAt.Value) : null,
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

                                                                        DateTime sessionDate;

                                                                        // ✅ تاریخ ایمن
                                                                        if (!string.IsNullOrWhiteSpace(dateShamsi))
                                                                        {
                                                                            try
                                                                            {
                                                                                 dateShamsi = dateShamsi
                                                                                .Replace('۰', '0')
                                                                                .Replace('۱', '1')
                                                                                .Replace('۲', '2')
                                                                                .Replace('۳', '3')
                                                                                .Replace('۴', '4')
                                                                                .Replace('۵', '5')
                                                                                .Replace('۶', '6')
                                                                                .Replace('۷', '7')
                                                                                .Replace('۸', '8')
                                                                                .Replace('۹', '9');
                                                                                 sessionDate = PersianDateConverter.ParseShamsiToDate(dateShamsi).Date;
                                                                            }
                                                                            catch
                                                                            {
                                                                                return BadRequest(new { error = "تاریخ نامعتبر است" });
                                                                            }
                                                                        }
                                                                        else
                                                                        {
                                                                            sessionDate = DateTime.UtcNow.Date;
                                                                        }

                                                                        var session = new AttendanceSession
                                                                        {
                                                                            Title = title.Trim(),
                                                                            Date = sessionDate,
                                                                            Location = string.IsNullOrWhiteSpace(location) ? null : location.Trim(),
                                                                            Period = finalPeriod,
                                                                            CreatedAt = DateTime.UtcNow,
                                                                            Records = new List<AttendanceRecord>() // ✅ مهم
                                                                        };

                                                                        // ✅ ساعت
                                                                        if (!string.IsNullOrWhiteSpace(startTime))
                                                                        {
                                                                            startTime = startTime
                                                                                .Replace('۰', '0').Replace('۱', '1').Replace('۲', '2')
                                                                                .Replace('۳', '3').Replace('۴', '4').Replace('۵', '5')
                                                                                .Replace('۶', '6').Replace('۷', '7').Replace('۸', '8')
                                                                                .Replace('۹', '9');

                                                                            if (!TimeSpan.TryParse(startTime, out var ts))
                                                                                return BadRequest(new { error = "فرمت ساعت نامعتبر است" });

                                                                            session.StartAt = sessionDate.Add(ts);
                                                                        }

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
                                                                                    CreatedAt = DateTime.UtcNow
                                                                                });
                                                                            }
                                                                        }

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
                                CreatedAt = DateTime.UtcNow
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
                session.DeletedAt = DateTime.UtcNow;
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

        // =========================================================
        // View: گزارش حضور و غیاب دانش‌آموز (فقط دکمه برای SWAL)
        // GET: /Attendance/StudentAttendanceReport
        // =========================================================

        //[HttpGet]
        //[Authorize] // یا هر چیزی که داری
        //public async Task<IActionResult> StudentAttendanceReport(long studentId, string fromShamsi, string toShamsi)
        //{
        //    // اگر درخواست از fetch/AJAX است => JSON
        //    var wantsJson =
        //        Request.Headers["X-Requested-With"] == "XMLHttpRequest" ||
        //        (Request.Headers["Accept"].ToString()?.Contains("application/json") ?? false);

        //    if (studentId <= 0)
        //    {
        //        if (wantsJson) return BadRequest(new { ok = false, message = "دانش‌آموز انتخاب نشده است." });
        //        TempData["NotifyType"] = "error";
        //        TempData["NotifyMessage"] = "دانش‌آموز انتخاب نشده است.";
        //        return RedirectToAction("AllSessions"); // یا هر اکشن صفحه شما
        //    }

        //    if (!PersianDateConverter.TryParseShamsiToDate(fromShamsi, out var fromDate) ||
        //        !PersianDateConverter.TryParseShamsiToDate(toShamsi, out var toDate))
        //    {
        //        if (wantsJson) return BadRequest(new { ok = false, message = "فرمت تاریخ نامعتبر است." });
        //        TempData["NotifyType"] = "error";
        //        TempData["NotifyMessage"] = "فرمت تاریخ نامعتبر است.";
        //        return RedirectToAction("AllSessions");
        //    }

        //    // ✅ اینجا دقیقاً همون کوئری‌ای که قبلاً برای گزارش نوشتی را استفاده کن
        //    // (من چون DB/مدل دقیق رو ندارم، ساختار کلی را می‌ذارم)
        //    // نکته: toDate را انتهای روز بگیر
        //    var toEnd = toDate.Date.AddDays(1).AddTicks(-1);

        //    // TODO: query your AttendanceRecords by studentId & session date range
        //    var rows = await _db.AttendanceRecords
        //        .AsNoTracking()
        //        .Where(r => r.StudentId == studentId)
        //        .Where(r => r.Session.StartAt >= fromDate && r.Session.StartAt <= toEnd)
        //        .OrderBy(r => r.Session.StartAt)
        //        .Select(r => new
        //        {
        //            photoSrc = r.Student.PhotoPath, // مسیر عکس
        //            fullName = r.Student.FirstName + " " + r.Student.LastName,
        //            nationalCode = r.Student.NationalCode,
        //            sessionDateTimeShamsi =
        //                PersianDateConverter.ToShamsiString(r.Session.Date) + " " +
        //                (r.Session.StartAt.HasValue ? r.Session.StartAt.Value.ToString("HH:mm") : ""),
        //            statusText = r.Status.ToString(), // یا مپ خودت
        //            note = r.Note,
        //            description = "" // اگر داری
        //        })
        //        .ToListAsync();

        //    var student = await _db.Students.AsNoTracking()
        //        .Where(s => s.Id == studentId)
        //        .Select(s => new
        //        {
        //            fullName = s.FirstName + " " + s.LastName,
        //            nationalCode = s.NationalCode,
        //            photoSrc = s.PhotoPath
        //        })
        //        .FirstOrDefaultAsync();

        //    var payload = new
        //    {
        //        generatedAt = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss"),
        //        fromShamsi,
        //        toShamsi,
        //        student,
        //        items = rows
        //    };

        //    if (wantsJson) return Ok(new { ok = true, payload });

        //    // ✅ اگر کسی مستقیم با مرورگر زد، View بده (اختیاری)
        //    return View(payload);
        //}

        // =========================================================
        // View: گزارش حضور و غیاب دانش‌آموز (فقط دکمه برای SWAL)
        // GET: /Attendance/StudentAttendanceReport
        // =========================================================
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

            if (!PersianDateConverter.TryParseShamsiToDate(fromShamsi, out var fromDate) ||
                !PersianDateConverter.TryParseShamsiToDate(toShamsi, out var toDate))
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
            var fromStart = fromDate.Date;
            var toEnd = toDate.Date.AddDays(1).AddTicks(-1);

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
                    var sessionDateTimeShamsi =
                        PersianDateConverter.ToShamsiString(r.SessionDate);

                    if (r.SessionStartAt.HasValue)
                    {
                        var sessionTime = r.SessionStartAt.Value;

                        // تعیین صبح یا عصر بر اساس ساعت جلسه
                        var dayPeriod = sessionTime.Hour < 12
                            ? "صبح"
                            : "عصر";

                        sessionDateTimeShamsi =
                            $"{dayPeriod} {sessionTime:HH:mm} - {sessionDateTimeShamsi}";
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
                generatedAt = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss"),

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
        [Authorize(Roles = "Admin,Developer")]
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

        // =========================================================
        // AJAX: گزارش حضور و غیاب در بازه شمسی
        // POST: /Attendance/StudentAttendanceReportData
        // Form: studentId, fromShamsi, toShamsi
        // =========================================================
        //[HttpPost]
        ////[Authorize(Roles = "Admin,Developer")]
        //[ValidateAntiForgeryToken]
        //public async Task<IActionResult> StudentAttendanceReport([FromForm] long studentId, [FromForm] string fromShamsi, [FromForm] string toShamsi)
        //{
        //    try
        //    {
        //        if (studentId <= 0)
        //            return BadRequest(new { ok = false, message = "دانش‌آموز انتخاب نشده است." });

        //        fromShamsi = (fromShamsi ?? "").Trim();
        //        toShamsi = (toShamsi ?? "").Trim();

        //        if (!PersianDateConverter.TryParseShamsiToDate(fromShamsi, out var fromMidday))
        //            return BadRequest(new { ok = false, message = "تاریخ شروع نامعتبر است." });

        //        if (!PersianDateConverter.TryParseShamsiToDate(toShamsi, out var toMidday))
        //            return BadRequest(new { ok = false, message = "تاریخ پایان نامعتبر است." });

        //        // ✅ چون Converter ساعت 12 می‌دهد، بازه روز را دستی می‌سازیم:
        //        var from = fromMidday.Date; // 00:00
        //        var to = toMidday.Date.AddDays(1).AddTicks(-1); // 23:59:59.9999999

        //        if (to < from)
        //            return BadRequest(new { ok = false, message = "تاریخ پایان نباید قبل از تاریخ شروع باشد." });

        //        var student = await _db.Students.AsNoTracking()
        //            .FirstOrDefaultAsync(s => s.Id == studentId);

        //        if (student == null)
        //            return NotFound(new { ok = false, message = "دانش‌آموز یافت نشد." });

        //        // ✅ فرض: AttendanceRecord.SessionId -> AttendanceSession
        //        // و AttendanceSession.Date (date) و StartAt/EndAt (datetime2) داری.
        //        var rows = await _db.AttendanceRecords.AsNoTracking()
        //            .Include(r => r.Session)
        //            .Where(r => r.StudentId == studentId)
        //            .Where(r => r.Session.Date >= from.Date && r.Session.Date <= to.Date)
        //            .OrderByDescending(r => r.Session.Date)
        //            .ThenByDescending(r => r.Session.StartAt)
        //            .Take(5000)
        //            .Select(r => new
        //            {
        //                session = new
        //                {
        //                    id = r.Session.Id,
        //                    title = r.Session.Title,

        //                    dateShamsi = PersianDateConverter.ToShamsiString(r.Session.Date),

        //                    startAtShamsi =
        //                        (r.Session.StartAt.HasValue
        //                            ? PersianDateConverter.ToShamsiString(r.Session.StartAt.Value) + " " + r.Session.StartAt.Value.ToString("HH:mm")
        //                            : PersianDateConverter.ToShamsiString(r.Session.Date) + " --:--"),

        //                    endAtShamsi =
        //                        (r.Session.EndAt.HasValue
        //                            ? PersianDateConverter.ToShamsiString(r.Session.EndAt.Value) + " " + r.Session.EndAt.Value.ToString("HH:mm")
        //                            : PersianDateConverter.ToShamsiString(r.Session.Date) + " --:--"),
        //                },

        //                status = r.Status.ToString(),
        //                note = r.Note,
        //                description = r.Session.Notes
        //            })
        //            .ToListAsync();

        //        var payload = new
        //        {
        //            generatedAt = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss"),
        //            fromShamsi,
        //            toShamsi,
        //            student = new
        //            {
        //                id = student.Id,
        //                fullName = (student.FirstName ?? "") + " " + (student.LastName ?? ""),
        //                nationalCode = student.NationalCode,
        //                imageUrl = student.PhotoPath // ✅ اگر نام فیلد تصویر فرق دارد اصلاح کن
        //            },
        //            rows
        //        };

        //        return Ok(new { ok = true, payload });
        //    }
        //    catch (Exception ex)
        //    {
        //        return StatusCode(500, new { ok = false, message = "خطای سرور", detail = ex.Message });
        //    }
        //}

    }
}
