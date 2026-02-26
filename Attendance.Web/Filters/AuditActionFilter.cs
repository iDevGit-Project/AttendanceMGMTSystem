using Attendance.Data.Conext;
using Attendance.Data.Identity;
using Attendance.Data.Security;
using Attendance.Web.Helpers;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using System.Security.Claims;

namespace Attendance.Web.Filters
{
    public class AuditActionFilter : IAsyncActionFilter
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<AuditActionFilter> _logger;

        public AuditActionFilter(ApplicationDbContext db, ILogger<AuditActionFilter> logger)
        {
            _db = db;
            _logger = logger;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            // اول اکشن اجرا شود
            var executed = await next();

            try
            {
                // فقط وقتی کاربر لاگین است
                var user = context.HttpContext.User;
                if (user?.Identity?.IsAuthenticated != true)
                    return;

                // فقط نقش Admin یا User (Developer ثبت نشود)
                if (!IsAdminOrUser(user))
                    return;

                // فقط CRUD واقعی (عملیات نوشتن/تغییر) => غیر GET
                var method = (context.HttpContext.Request.Method ?? "GET").ToUpperInvariant();
                if (method == "GET" || method == "HEAD" || method == "OPTIONS")
                    return;

                // مسیرهای سیستمی که نباید لاگ شوند
                var path = context.HttpContext.Request.Path.Value ?? "";
                if (IsIgnoredPath(path))
                    return;

                // فقط اگر موفق/ناموفق بودن اکشن برای CRUD مهم است (همه حالت‌ها ثبت می‌شود)
                var statusCode = ExtractStatusCode(executed);

                // استخراج اطلاعات کاربر
                var userId = user.FindFirstValue(ClaimTypes.NameIdentifier);
                var userName = user.Identity?.Name;

                // نقش را ثبت کن
                var role =
                    user.IsInRole("Admin") ? "Admin" :
                    user.IsInRole("User") ? "User" :
                    null;

                // نام اکشن (مثال: Students.Create)
                var controller = context.RouteData.Values["controller"]?.ToString() ?? "";
                var action = context.RouteData.Values["action"]?.ToString() ?? "";
                var actionKey = $"{controller}.{action}";

                // IP و UA
                var ip = context.HttpContext.Connection.RemoteIpAddress?.ToString() ?? "";
                var ua = context.HttpContext.Request.Headers.UserAgent.ToString();

                // تاریخ شمسی اگر قبلاً helper داری اینجا بزن (فعلاً همان AtShamsi از قبل)
                var nowUtc = DateTime.UtcNow;
                var shamsi = ToShamsiDateTime(nowUtc); // اگر Helper خودت داری جایگزین کن

                // دیتا (اختیاری) - برای CRUD بهتره خلاصه باشه
                // پیشنهاد: فقط کلیدهای مهم یا id ها (نه کل فرم)
                var data = TryBuildSafeData(context);

                var audit = new AuditEvent
                {
                    UserId = userId,
                    UserName = userName,
                    Role = role,

                    Category = "DataChange", // چون فقط CRUD نوشتنی داریم
                    Action = actionKey,
                    Method = method,
                    Path = path,

                    Ip = ip,
                    UserAgent = ua,

                    AtUtc = nowUtc,
                    AtShamsi = shamsi,

                    Data = data
                };

                _db.AuditEvents.Add(audit);
                await _db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // لاگ گرفتن نباید باعث fail شدن اکشن اصلی شود
                _logger.LogError(ex, "AuditActionFilter failed.");
            }
        }

        private static bool IsAdminOrUser(ClaimsPrincipal user)
        {
            // فقط این دو نقش
            if (user.IsInRole("Developer")) return false;
            return user.IsInRole("Admin") || user.IsInRole("User");
        }

        private static bool IsIgnoredPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) return true;

            path = path.ToLowerInvariant();

            // مسیرهایی که اصلاً نمی‌خواهیم ثبت شوند (قابل تغییر)
            if (path.StartsWith("/security")) return true;
            if (path.StartsWith("/account")) return true; // login/logout/otp و...
            if (path.StartsWith("/home")) return true;

            // فایل‌ها/استاتیک
            if (path.StartsWith("/css") || path.StartsWith("/js") || path.StartsWith("/lib")) return true;

            return false;
        }

        private static int? ExtractStatusCode(ActionExecutedContext executed)
        {
            // اگر Result از نوع StatusCodeResult باشد
            if (executed.Result is StatusCodeResult sc1)
                return sc1.StatusCode;

            // اگر ObjectResult باشد
            if (executed.Result is ObjectResult sc2)
                return sc2.StatusCode;

            // اگر Redirect باشد عملاً موفق بوده؛ ولی برای CRUD ممکن است رخ دهد
            // اگر خواستی می‌تونی 302 برگردانی
            if (executed.Result is RedirectResult or RedirectToActionResult)
                return 302;

            return null;
        }

        private static string? TryBuildSafeData(ActionExecutingContext context)
        {
            try
            {
                // فقط کلیدهای Route و پارامترهای ساده (نه فرم کامل)
                // این کار حجم را خیلی کم می‌کند.
                var dict = new Dictionary<string, object?>();

                foreach (var kv in context.RouteData.Values)
                {
                    dict[kv.Key] = kv.Value?.ToString();
                }

                // اگر اکشن پارامتر "id" دارد، ثبتش کن
                if (context.ActionArguments.TryGetValue("id", out var idVal) && idVal != null)
                    dict["id"] = idVal;

                // اگر خواستی، اسم Model هم ثبت شود (بدون serialize کامل)
                if (context.ActionArguments.Count > 0)
                    dict["argsCount"] = context.ActionArguments.Count;

                return System.Text.Json.JsonSerializer.Serialize(dict);
            }
            catch
            {
                return null;
            }
        }

        // اگر helper شمسی داری همونو صدا بزن. این یک placeholder است.
        private static string ToShamsiDateTime(DateTime utc)
        {
            // اگر قبلاً در پروژه ToShamsi داشتی، همینجا جایگزین کن
            // فعلاً فقط تاریخ میلادی UTC را می‌دهیم تا null نشود
            return utc.ToString("yyyy/MM/dd HH:mm:ss");
        }
    }

    // در صورتی که بخواهیم هرنوع عملیاتی در سایت بررسی و ثبت شود از کدهای کترلر زیر استفاده میکنیم.
    //public class AuditActionFilter : IAsyncActionFilter
    //{
    //    private readonly ApplicationDbContext _db;
    //    private readonly UserManager<AppUser> _userManager;
    //    private readonly ILogger<AuditActionFilter> _logger;

    //    public AuditActionFilter(ApplicationDbContext db,UserManager<AppUser> userManager,ILogger<AuditActionFilter> logger)
    //    {
    //        _db = db;
    //        _userManager = userManager;
    //        _logger = logger;
    //    }

    //    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    //    {
    //        var http = context.HttpContext;

    //        // اطلاعات پایه قبل از اجرا
    //        var method = http.Request.Method ?? "GET";
    //        var path = (http.Request.Path.HasValue ? http.Request.Path.Value : "") + http.Request.QueryString;

    //        var controller = context.RouteData.Values["controller"]?.ToString() ?? "";
    //        var action = context.RouteData.Values["action"]?.ToString() ?? "";
    //        var actionName = (!string.IsNullOrWhiteSpace(controller) && !string.IsNullOrWhiteSpace(action))
    //            ? $"{controller}.{action}"
    //            : (context.ActionDescriptor.DisplayName ?? "");

    //        // IP
    //        var ip = http.Connection.RemoteIpAddress?.ToString() ?? "";
    //        if (ip == "::1") ip = "127.0.0.1";

    //        var ua = http.Request.Headers.UserAgent.ToString();

    //        // کاربر (ممکنه anonymous باشه)
    //        string? userId = null;
    //        string? userName = null;
    //        string? role = null;

    //        if (http.User?.Identity?.IsAuthenticated == true)
    //        {
    //            userId = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
    //            userName = http.User.Identity?.Name;

    //            if (!string.IsNullOrWhiteSpace(userId))
    //            {
    //                try
    //                {
    //                    var user = await _userManager.FindByIdAsync(userId);
    //                    if (user != null)
    //                    {
    //                        var roles = await _userManager.GetRolesAsync(user);
    //                        role = roles.FirstOrDefault();
    //                    }
    //                }
    //                catch (Exception ex)
    //                {
    //                    // اگر احیاناً مشکل Role/UserManager بود، ثبت Audit را متوقف نکن
    //                    _logger.LogWarning(ex, "Audit: cannot resolve roles for userId={UserId}", userId);
    //                }
    //            }
    //        }

    //        // زمان
    //        var atUtc = DateTime.UtcNow;
    //        // اگر PersianDateConverter با UTC مشکل دارد، DateTime.Now بگذار
    //        var atShamsi = PersianDateConverter.ToShamsiString(DateTime.Now);

    //        // اجرای اکشن و گرفتن نتیجه
    //        ActionExecutedContext executed;
    //        try
    //        {
    //            executed = await next();
    //        }
    //        catch (Exception ex)
    //        {
    //            // اگر اکشن exception داد، باز هم Audit ثبت می‌کنیم
    //            await SaveAuditSafeAsync(new AuditEvent
    //            {
    //                UserId = userId,
    //                UserName = userName,
    //                Role = role,
    //                Category = "Action",
    //                Action = actionName,
    //                Method = method,
    //                Path = path ?? "",
    //                Ip = ip,
    //                UserAgent = ua ?? "",
    //                AtUtc = atUtc,
    //                AtShamsi = atShamsi,
    //                Data = $"EX:{ex.GetType().Name} | {ex.Message}"
    //            });

    //            throw;
    //        }

    //        // Success / Fail را تشخیص بده (بدون اینکه مدل تو را تغییر بدیم، داخل Data می‌ذاریم)
    //        var status =
    //            executed.Exception != null ? "Error" :
    //            (executed.Result is Microsoft.AspNetCore.Mvc.Infrastructure.IStatusCodeActionResult sc && sc.StatusCode >= 400) ? "Fail" :
    //            "Success";

    //        // کد وضعیت (اگر قابل استخراج بود)
    //        int? statusCode = null;
    //        if (executed.Result is Microsoft.AspNetCore.Mvc.Infrastructure.IStatusCodeActionResult codeRes)
    //            statusCode = codeRes.StatusCode;

    //        var data = $"Status={status}" +
    //                   (statusCode.HasValue ? $" | Code={statusCode.Value}" : "");

    //        await SaveAuditSafeAsync(new AuditEvent
    //        {
    //            UserId = userId,
    //            UserName = userName,
    //            Role = role,
    //            Category = "Action",
    //            Action = actionName,
    //            Method = method,
    //            Path = path ?? "",
    //            Ip = ip,
    //            UserAgent = ua ?? "",
    //            AtUtc = DateTime.UtcNow,
    //            AtShamsi = PersianDateConverter.ToShamsiString(DateTime.Now),
    //            Data = data
    //        });
    //    }

    //    private async Task SaveAuditSafeAsync(AuditEvent ev)
    //    {
    //        try
    //        {
    //            _db.AuditEvents.Add(ev);
    //            await _db.SaveChangesAsync();
    //        }
    //        catch (Exception ex)
    //        {
    //            // Audit نباید باعث Down شدن سیستم شود
    //            _logger.LogError(ex, "Audit Save failed for Action={Action} Path={Path}", ev.Action, ev.Path);
    //        }
    //    }
    //}
}
