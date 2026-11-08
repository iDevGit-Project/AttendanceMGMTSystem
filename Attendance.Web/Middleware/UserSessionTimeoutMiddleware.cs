using Attendance.Data.Conext;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Attendance.Web.Middleware
{
    /// <summary>
    /// کنترل اعتبار نشست کاربران بر اساس آخرین فعالیت ثبت‌شده.
    ///
    /// این Middleware زمان آخرین فعالیت را تمدید نمی‌کند.
    /// تمدید نشست فقط توسط Endpoint اختصاصی RenewSession انجام می‌شود.
    /// </summary>
    public sealed class UserSessionTimeoutMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<UserSessionTimeoutMiddleware> _logger;

        public UserSessionTimeoutMiddleware(
            RequestDelegate next,
            ILogger<UserSessionTimeoutMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            // ==============================================
            // 1. Skip Anonymous Users
            // ==============================================

            if (context.User?.Identity?.IsAuthenticated != true)
            {
                await _next(context);
                return;
            }

            // ==============================================
            // 2. Skip AllowAnonymous Endpoints
            // ==============================================

            var endpoint = context.GetEndpoint();

            if (endpoint?.Metadata.GetMetadata<
                Microsoft.AspNetCore.Authorization.IAllowAnonymous>() != null)
            {
                await _next(context);
                return;
            }

            // ==============================================
            // 3. Read Configuration
            // ==============================================

            var configuration =
                context.RequestServices
                    .GetRequiredService<IConfiguration>();

            var idleTimeoutMinutes =
                configuration.GetValue<int?>(
                    "SessionTimeout:IdleMinutes") ?? 120;

            if (idleTimeoutMinutes < 1)
            {
                idleTimeoutMinutes = 120;
            }

            var idleTimeout =
                TimeSpan.FromMinutes(idleTimeoutMinutes);

            // ==============================================
            // 4. Get Identity User ID
            // ==============================================

            var userId = context.User.FindFirstValue(
                ClaimTypes.NameIdentifier);

            if (string.IsNullOrWhiteSpace(userId))
            {
                await RejectSessionAsync(
                    context,
                    "InvalidIdentity",
                    null);

                return;
            }

            // ==============================================
            // 5. Get Current Session ID
            // ==============================================

            var sessionIdValue =
                context.Session.GetString("CurrentSessionId");

            if (!long.TryParse(sessionIdValue, out var sessionId)
                || sessionId <= 0)
            {
                _logger.LogWarning(
                    "Missing or invalid session ID for user {UserId}",
                    userId);

                await RejectSessionAsync(
                    context,
                    "InvalidSession",
                    null);

                return;
            }

            // ==============================================
            // 6. Retrieve Session From SQL Server
            // ==============================================

            var db = context.RequestServices
                .GetRequiredService<ApplicationDbContext>();

            var session = await db.UserSessions
                .AsNoTracking()
                .Where(s =>
                    s.Id == sessionId &&
                    s.UserId == userId)
                .Select(s => new
                {
                    s.Id,
                    s.LoginAtUtc,
                    s.LastActivityAtUtc,
                    s.LogoutAtUtc
                })
                .FirstOrDefaultAsync(
                    context.RequestAborted);

            // ==============================================
            // 7. Check Session Existence
            // ==============================================

            if (session == null)
            {
                _logger.LogWarning(
                    "Session {SessionId} was not found for user {UserId}",
                    sessionId,
                    userId);

                await RejectSessionAsync(
                    context,
                    "InvalidSession",
                    null);

                return;
            }

            // ==============================================
            // 8. Check Closed Session
            // ==============================================

            if (session.LogoutAtUtc.HasValue)
            {
                await RejectSessionAsync(
                    context,
                    "SessionClosed",
                    null);

                return;
            }

            // ==============================================
            // 9. Calculate Last Activity
            // ==============================================

            var nowUtc = DateTime.UtcNow;

            var lastActivityUtc =
                session.LastActivityAtUtc ?? session.LoginAtUtc;

            var idleDuration = nowUtc - lastActivityUtc;

            // ==============================================
            // 10. Check Idle Timeout
            // ==============================================

            if (idleDuration >= idleTimeout)
            {
                // ثبت خروج تنها در صورتی که نشست هنوز باز باشد
                // و زمان آخرین فعالیت همچنان منقضی محسوب شود.

                var cutoffUtc = nowUtc - idleTimeout;

                var affectedRows = await db.UserSessions
                    .Where(s =>
                        s.Id == sessionId &&
                        s.UserId == userId &&
                        s.LogoutAtUtc == null &&
                        (
                            (s.LastActivityAtUtc != null &&
                             s.LastActivityAtUtc <= cutoffUtc)
                            ||
                            (s.LastActivityAtUtc == null &&
                             s.LoginAtUtc <= cutoffUtc)
                        ))
                    .ExecuteUpdateAsync(
                        setters => setters
                            .SetProperty(
                                s => s.LogoutAtUtc,
                                nowUtc)
                            .SetProperty(
                                s => s.LogoutReason,
                                "IdleTimeout"),
                        context.RequestAborted);

                if (affectedRows > 0)
                {
                    _logger.LogInformation(
                        "User session expired. UserId: {UserId}, SessionId: {SessionId}",
                        userId,
                        sessionId);

                    await RejectSessionAsync(
                        context,
                        "IdleTimeout",
                        sessionId);

                    return;
                }

                // ممکن است یک درخواست هم‌زمان،
                // زمان فعالیت را به‌روزرسانی کرده باشد.
                // در این حالت درخواست فعلی را ادامه نمی‌دهیم
                // تا وضعیت جدید نشست در درخواست بعدی بررسی شود.

                context.Response.StatusCode =
                    StatusCodes.Status409Conflict;

                await context.Response.WriteAsJsonAsync(new
                {
                    success = false,
                    message =
                        "وضعیت نشست تغییر کرده است. درخواست را دوباره ارسال کنید."
                });

                return;
            }

            // ==============================================
            // 11. Valid Session
            // ==============================================

            await _next(context);
        }

        // =================================================
        // Reject Invalid / Expired Session
        // =================================================

        private async Task RejectSessionAsync(
            HttpContext context,
            string reason,
            long? sessionId)
        {
            _logger.LogWarning(
                "User session rejected. Reason: {Reason}, SessionId: {SessionId}",
                reason,
                sessionId);

            // حذف شناسه نشست
            context.Session.Remove("CurrentSessionId");

            // حذف کوکی احراز هویت Identity
            await context.SignOutAsync(
                IdentityConstants.ApplicationScheme);

            // تشخیص درخواست‌های AJAX / API
            var isAjax = string.Equals(
                context.Request.Headers["X-Requested-With"],
                "XMLHttpRequest",
                StringComparison.OrdinalIgnoreCase);

            var isApi =
                context.Request.Path.StartsWithSegments("/api");

            var acceptsJson =
                context.Request.Headers.Accept.ToString()
                    .Contains(
                        "application/json",
                        StringComparison.OrdinalIgnoreCase);

            if (isAjax || isApi || acceptsJson)
            {
                context.Response.StatusCode =
                    StatusCodes.Status401Unauthorized;

                await context.Response.WriteAsJsonAsync(new
                {
                    success = false,
                    expired = true,
                    reason,
                    message =
                        "نشست کاربری شما پایان یافته است. لطفاً دوباره وارد سیستم شوید."
                });

                return;
            }

            context.Response.Redirect("/Account/Login");
        }
    }
}
