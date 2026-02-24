using Attendance.Data.Conext;
using Attendance.Data.Security;
using Attendance.Web.Services.SecurityAudit;
using Microsoft.AspNetCore.Mvc.Filters;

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
            var executed = await next();

            // فقط برای کاربران لاگین‌کرده
            var user = context.HttpContext.User;
            if (user?.Identity?.IsAuthenticated != true) return;

            try
            {
                var userId = user.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var userName = user.Identity?.Name;

                var role =
                    user.IsInRole("Developer") ? "nextlab" :
                    user.IsInRole("Admin") ? "Admin" :
                    user.IsInRole("User") ? "User" : null;

                var ip = SecurityAuditHelpers.GetClientIp(context.HttpContext);
                var ua = context.HttpContext.Request.Headers.UserAgent.ToString();
                var (os, browser) = SecurityAuditHelpers.ParseUaBasic(ua);

                var actionName = $"{context.RouteData.Values["controller"]}.{context.RouteData.Values["action"]}";

                var ev = new AuditEvent
                {
                    UserId = userId,
                    UserName = userName,
                    Role = role,
                    Category = "Action",
                    Action = actionName,
                    Method = context.HttpContext.Request.Method,
                    Path = context.HttpContext.Request.Path,
                    Ip = ip,
                    UserAgent = ua,
                    AtUtc = DateTime.UtcNow,
                    AtShamsi = SecurityAuditHelpers.ToShamsi(DateTime.UtcNow),
                    Data = null
                };

                _db.AuditEvents.Add(ev);
                await _db.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AuditActionFilter failed.");
            }
        }
    }

}
