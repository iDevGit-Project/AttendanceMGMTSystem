using System.Globalization;
using System.Text.RegularExpressions;

namespace Attendance.Web.Helpers
{
    public static class PersianDateConverter
    {
        private static readonly PersianCalendar pc = new PersianCalendar();

        public static bool TryParseShamsiToDate(
            string shamsi,
            out DateTime date)
        {
            date = default;

            if (string.IsNullOrWhiteSpace(shamsi))
                return false;

            var parts = shamsi.Split('/');
            if (parts.Length != 3)
                return false;

            if (!int.TryParse(parts[0], out int y) ||
                !int.TryParse(parts[1], out int m) ||
                !int.TryParse(parts[2], out int d))
                return false;

            try
            {
                // ⬅️ ساعت 12 ظهر (امن)
                date = pc.ToDateTime(y, m, d, 12, 0, 0, 0);
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static DateTime ParseShamsiToDate(string shamsi)
        {
            if (!TryParseShamsiToDate(shamsi, out var d))
                throw new ArgumentException("Invalid shamsi date");

            return d;
        }

        public static string ToShamsiString(DateTime? date)
        {
            if (!date.HasValue) return "";

            var d = date.Value;
            return $"{pc.GetYear(d):0000}/{pc.GetMonth(d):00}/{pc.GetDayOfMonth(d):00}";
        }
    }
}
