using Attendance.Data.Conext;
using Attendance.Data.Security; // اگر AuditEvent و UserSession داخل این namespace هستند، در غیر اینصورت این خط را مطابق پروژه‌ات اصلاح کن
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace Attendance.Web.Controllers
{
    [Authorize(Roles = "Developer")]
    public class SecurityController : Controller
    {
        private readonly ApplicationDbContext _db;
        private readonly IConfiguration _config;

        public SecurityController(ApplicationDbContext db, IConfiguration config)
        {
            _db = db;
            _config = config;
        }

        // =========================================
        // Sessions
        // GET: /Security/Sessions?page=1&pageSize=20
        // =========================================
        [HttpGet]
        public async Task<IActionResult> Sessions(int page = 1, int pageSize = 20)
        {
            if (page < 1) page = 1;
            if (pageSize < 5) pageSize = 5;
            if (pageSize > 100) pageSize = 100;

            var query = _db.UserSessions.AsNoTracking().OrderByDescending(x => x.LoginAtUtc);

            var total = await query.CountAsync();
            var items = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var vm = new SessionsListVm
            {
                Page = page,
                PageSize = pageSize,
                Total = total,
                Items = items
            };

            return View(vm);
        }

        // GET: /Security/SessionReportData?id=123
        [HttpGet]
        public async Task<IActionResult> SessionReportData(long id)
        {
            var s = await _db.UserSessions.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (s == null) return NotFound(new { ok = false, message = "رکورد یافت نشد." });

            var payload = new
            {
                generatedAt = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss"),
                session = new
                {
                    id = s.Id,
                    userId = s.UserId,
                    userName = s.UserName,
                    roleAtLogin = s.RoleAtLogin,
                    ip = s.Ip,
                    userAgent = s.UserAgent,
                    os = s.Os,
                    browser = s.Browser,
                    loginAtShamsi = s.LoginAtShamsi,
                    logoutAtShamsi = s.LogoutAtShamsi,
                    loginAtUtc = s.LoginAtUtc,
                    logoutAtUtc = s.LogoutAtUtc,
                    isSuccessLogin = s.IsSuccessLogin,
                    isOtpLogin = s.IsOtpLogin,
                    isNetworkSuspected = s.IsNetworkSuspected,
                    networkSuspectReason = s.NetworkSuspectReason
                }
            };

            return Ok(new { ok = true, payload });
        }

        // =========================================
        // GET: /Security/AuditEvents
        [HttpGet]
        public async Task<IActionResult> AuditEvents(int page = 1, int pageSize = 30, string? q = null)
        {
            if (page < 1) page = 1;
            if (pageSize < 10) pageSize = 10;
            if (pageSize > 200) pageSize = 200;

            var query = _db.AuditEvents.AsNoTracking();

            if (!string.IsNullOrWhiteSpace(q))
            {
                q = q.Trim();
                query = query.Where(x =>
                    (x.UserName != null && x.UserName.Contains(q)) ||
                    (x.Action != null && x.Action.Contains(q)) ||
                    (x.Path != null && x.Path.Contains(q)) ||
                    (x.Ip != null && x.Ip.Contains(q)));
            }

            var total = await query.CountAsync();

            var items = await query
                .OrderByDescending(x => x.AtUtc)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var vm = new AuditEventsListVm
            {
                Items = items,
                Page = page,
                PageSize = pageSize,
                Total = total,
                Q = q
            };

            return View(vm);
        }

        // GET: /Security/AuditEventsReportData
        [HttpGet]
        public async Task<IActionResult> AuditEventsReportData(DateTime? fromUtc = null, DateTime? toUtc = null, int page = 1, int pageSize = 200)
        {
            if (page < 1) page = 1;
            if (pageSize < 50) pageSize = 50;
            if (pageSize > 2000) pageSize = 2000;

            var q = _db.AuditEvents.AsNoTracking();

            if (fromUtc.HasValue) q = q.Where(x => x.AtUtc >= fromUtc.Value);
            if (toUtc.HasValue) q = q.Where(x => x.AtUtc <= toUtc.Value);

            var total = await q.CountAsync();

            var data = await q
                .OrderByDescending(x => x.AtUtc)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new
                {
                    id = x.Id,
                    atUtc = x.AtUtc,
                    atShamsi = x.AtShamsi,
                    userName = x.UserName,
                    role = x.Role,
                    action = x.Action,
                    method = x.Method,
                    path = x.Path,
                    ip = x.Ip
                })
                .ToListAsync();

            return Ok(new { ok = true, items = data, page, pageSize, total });
        }

        [HttpGet]
        public IActionResult AuditEventsReport()
        {
            return View();
        }

        [HttpGet]
        public async Task<IActionResult> AuditReportData(long id)
        {
            var a = await _db.AuditEvents.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            if (a == null) return NotFound(new { ok = false, message = "رکورد یافت نشد." });

            var payload = new
            {
                generatedAt = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss"),
                audit = new
                {
                    id = a.Id,
                    userId = a.UserId,
                    userName = a.UserName,
                    role = a.Role,
                    category = a.Category,
                    action = a.Action,
                    method = a.Method,
                    path = a.Path,
                    ip = a.Ip,
                    userAgent = a.UserAgent,
                    atUtc = a.AtUtc,
                    atShamsi = a.AtShamsi,
                    data = a.Data
                }
            };

            return Ok(new { ok = true, payload });
        }

        // =========================================
        // DB Optimize (NEW) - Developer only
        // POST: /Security/DbOptimize
        // =========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DbOptimize()
        {
            // نکته: این عملیات سنگین است؛ بهتر است در ساعات کم‌ترافیک اجرا شود
            // اگر اسم جدول‌ها در دیتابیس متفاوت است، نام‌ها را مطابق DB تنظیم کن.
            var sql = @"
                EXEC sp_updatestats;

                BEGIN TRY
                    ALTER INDEX ALL ON AuditEvents REBUILD;
                END TRY BEGIN CATCH END CATCH;

                BEGIN TRY
                    ALTER INDEX ALL ON LoginAttempts REBUILD;
                END TRY BEGIN CATCH END CATCH;

                BEGIN TRY
                    ALTER INDEX ALL ON UserSessions REBUILD;
                END TRY BEGIN CATCH END CATCH;
            ";

            await _db.Database.ExecuteSqlRawAsync(sql);

            TempData["NotifyType"] = "success";
            TempData["NotifyMessage"] = "بهینه‌سازی دیتابیس با موفقیت انجام شد.";
            TempData["NotifyRedirect"] = Url.Action(nameof(AuditEvents), "Security") ?? "";

            return RedirectToAction(nameof(AuditEvents));
        }

        // =========================================
        // DB Backup (NEW) - Developer only
        // POST: /Security/DbBackup
        // =========================================
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DbBackup()
        {
            var backupFolder = _config["DbBackup:BackupFolder"];
            if (string.IsNullOrWhiteSpace(backupFolder))
            {
                TempData["NotifyType"] = "error";
                TempData["NotifyMessage"] = "مسیر بکاپ در appsettings.json تنظیم نشده است. (DbBackup:BackupFolder)";
                TempData["NotifyRedirect"] = "";
                return RedirectToAction(nameof(AuditEvents));
            }

            var cs = _db.Database.GetConnectionString();
            var csb = new SqlConnectionStringBuilder(cs);
            var dbName = csb.InitialCatalog;

            var fileName = $"{dbName}_{DateTime.UtcNow:yyyyMMdd_HHmmss}.bak";
            var fullPath = System.IO.Path.Combine(backupFolder, fileName);

            var sql = $@"
                BACKUP DATABASE [{dbName}]
                TO DISK = N'{fullPath}'
                WITH INIT, COMPRESSION, STATS = 10;
            ";

            await using var conn = new SqlConnection(cs);
            await conn.OpenAsync();

            await using var cmd = new SqlCommand(sql, conn)
            {
                CommandType = CommandType.Text,
                CommandTimeout = 60 * 30 // 30 دقیقه
            };

            await cmd.ExecuteNonQueryAsync();

            TempData["NotifyType"] = "success";
            TempData["NotifyMessage"] = $"بکاپ با موفقیت ساخته شد: {fileName}";
            TempData["NotifyRedirect"] = Url.Action(nameof(AuditEvents), "Security") ?? "";

            return RedirectToAction(nameof(AuditEvents));
        }
    }

    // ViewModel برای لیست + Pagination (Sessions) - بدون تغییر
    public class SessionsListVm
    {
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int Total { get; set; }
        public List<UserSession> Items { get; set; } = new();

        public int TotalPages => (int)Math.Ceiling(Total / (double)PageSize);
    }
}
