using Attendance.Data.Conext;
using Attendance.Data.Identity;
using Attendance.Data.Security;
using Attendance.Web.Helpers;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using System.Security.Claims;

namespace Attendance.Web.Filters
{
    public class AuditActionFilter : IAsyncActionFilter
    {
        private readonly ApplicationDbContext _db;
        private readonly UserManager<AppUser> _userManager;
        private readonly ILogger<AuditActionFilter> _logger;

        public AuditActionFilter(ApplicationDbContext db,UserManager<AppUser> userManager,ILogger<AuditActionFilter> logger)
        {
            _db = db;
            _userManager = userManager;
            _logger = logger;
        }

        public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
        {
            var http = context.HttpContext;

            // اطلاعات پایه قبل از اجرا
            var method = http.Request.Method ?? "GET";
            var path = (http.Request.Path.HasValue ? http.Request.Path.Value : "") + http.Request.QueryString;

            var controller = context.RouteData.Values["controller"]?.ToString() ?? "";
            var action = context.RouteData.Values["action"]?.ToString() ?? "";
            var actionName = (!string.IsNullOrWhiteSpace(controller) && !string.IsNullOrWhiteSpace(action))
                ? $"{controller}.{action}"
                : (context.ActionDescriptor.DisplayName ?? "");

            // IP
            var ip = http.Connection.RemoteIpAddress?.ToString() ?? "";
            if (ip == "::1") ip = "127.0.0.1";

            var ua = http.Request.Headers.UserAgent.ToString();

            // کاربر (ممکنه anonymous باشه)
            string? userId = null;
            string? userName = null;
            string? role = null;

            if (http.User?.Identity?.IsAuthenticated == true)
            {
                userId = http.User.FindFirstValue(ClaimTypes.NameIdentifier);
                userName = http.User.Identity?.Name;

                if (!string.IsNullOrWhiteSpace(userId))
                {
                    try
                    {
                        var user = await _userManager.FindByIdAsync(userId);
                        if (user != null)
                        {
                            var roles = await _userManager.GetRolesAsync(user);
                            role = roles.FirstOrDefault();
                        }
                    }
                    catch (Exception ex)
                    {
                        // اگر احیاناً مشکل Role/UserManager بود، ثبت Audit را متوقف نکن
                        _logger.LogWarning(ex, "Audit: cannot resolve roles for userId={UserId}", userId);
                    }
                }
            }

            // زمان
            var atUtc = DateTime.UtcNow;
            // اگر PersianDateConverter با UTC مشکل دارد، DateTime.Now بگذار
            var atShamsi = PersianDateConverter.ToShamsiString(DateTime.Now);

            // اجرای اکشن و گرفتن نتیجه
            ActionExecutedContext executed;
            try
            {
                executed = await next();
            }
            catch (Exception ex)
            {
                // اگر اکشن exception داد، باز هم Audit ثبت می‌کنیم
                await SaveAuditSafeAsync(new AuditEvent
                {
                    UserId = userId,
                    UserName = userName,
                    Role = role,
                    Category = "Action",
                    Action = actionName,
                    Method = method,
                    Path = path ?? "",
                    Ip = ip,
                    UserAgent = ua ?? "",
                    AtUtc = atUtc,
                    AtShamsi = atShamsi,
                    Data = $"EX:{ex.GetType().Name} | {ex.Message}"
                });

                throw;
            }

            // Success / Fail را تشخیص بده (بدون اینکه مدل تو را تغییر بدیم، داخل Data می‌ذاریم)
            var status =
                executed.Exception != null ? "Error" :
                (executed.Result is Microsoft.AspNetCore.Mvc.Infrastructure.IStatusCodeActionResult sc && sc.StatusCode >= 400) ? "Fail" :
                "Success";

            // کد وضعیت (اگر قابل استخراج بود)
            int? statusCode = null;
            if (executed.Result is Microsoft.AspNetCore.Mvc.Infrastructure.IStatusCodeActionResult codeRes)
                statusCode = codeRes.StatusCode;

            var data = $"Status={status}" +
                       (statusCode.HasValue ? $" | Code={statusCode.Value}" : "");

            await SaveAuditSafeAsync(new AuditEvent
            {
                UserId = userId,
                UserName = userName,
                Role = role,
                Category = "Action",
                Action = actionName,
                Method = method,
                Path = path ?? "",
                Ip = ip,
                UserAgent = ua ?? "",
                AtUtc = DateTime.UtcNow,
                AtShamsi = PersianDateConverter.ToShamsiString(DateTime.Now),
                Data = data
            });
        }

        private async Task SaveAuditSafeAsync(AuditEvent ev)
        {
            try
            {
                _db.AuditEvents.Add(ev);
                await _db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                // Audit نباید باعث Down شدن سیستم شود
                _logger.LogError(ex, "Audit Save failed for Action={Action} Path={Path}", ev.Action, ev.Path);
            }
        }
    }
}
