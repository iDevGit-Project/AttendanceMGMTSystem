using System.Globalization;

namespace Attendance.Web.Services.SecurityAudit
{
    public static class SecurityAuditHelpers
    {
        public static string ToShamsi(DateTime utc)
        {
            var dt = utc.ToLocalTime();
            var pc = new PersianCalendar();
            var y = pc.GetYear(dt);
            var m = pc.GetMonth(dt);
            var d = pc.GetDayOfMonth(dt);
            var hh = dt.Hour;
            var mm = dt.Minute;
            var ss = dt.Second;
            return $"{y:0000}/{m:00}/{d:00} {hh:00}:{mm:00}:{ss:00}";
        }

        public static string GetClientIp(HttpContext ctx)
        {
            // اگر روی هاست هستی، ممکنه پشت Reverse Proxy باشی
            var xff = ctx.Request.Headers["X-Forwarded-For"].ToString();
            if (!string.IsNullOrWhiteSpace(xff))
            {
                var first = xff.Split(',')[0].Trim();
                if (!string.IsNullOrWhiteSpace(first)) return first;
            }

            var xrip = ctx.Request.Headers["X-Real-IP"].ToString();
            if (!string.IsNullOrWhiteSpace(xrip)) return xrip.Trim();

            var ip = ctx.Connection.RemoteIpAddress?.ToString() ?? "";
            if (ip == "::1") return "127.0.0.1";
            return ip;
        }

        public static (string os, string browser) ParseUaBasic(string ua)
        {
            ua = ua ?? "";
            string os =
                ua.Contains("Windows") ? "Windows" :
                ua.Contains("Android") ? "Android" :
                ua.Contains("iPhone") || ua.Contains("iPad") ? "iOS" :
                ua.Contains("Mac OS") ? "macOS" :
                ua.Contains("Linux") ? "Linux" : "Unknown";

            string browser =
                ua.Contains("Edg/") ? "Edge" :
                ua.Contains("Chrome/") && !ua.Contains("Edg/") ? "Chrome" :
                ua.Contains("Firefox/") ? "Firefox" :
                ua.Contains("Safari/") && !ua.Contains("Chrome/") ? "Safari" :
                "Unknown";

            return (os, browser);
        }
    }

}
