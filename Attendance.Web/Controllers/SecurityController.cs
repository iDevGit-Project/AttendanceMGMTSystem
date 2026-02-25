using Attendance.Data.Conext;
using Attendance.Data.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Attendance.Web.Controllers
{
    [Authorize(Roles = "Developer")]
    public class SecurityController : Controller
    {
        private readonly ApplicationDbContext _db;

        public SecurityController(ApplicationDbContext db)
        {
            _db = db;
        }

        // GET: /Security/Sessions?page=1&pageSize=20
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

            // داده‌های گزارش (هم‌استایل students.details.js)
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
    }

    // ViewModel برای لیست + Pagination
    public class SessionsListVm
    {
        public int Page { get; set; }
        public int PageSize { get; set; }
        public int Total { get; set; }
        public List<UserSession> Items { get; set; } = new();

        public int TotalPages => (int)Math.Ceiling(Total / (double)PageSize);
    }

}
