using System.Globalization;
using System.Text.RegularExpressions;

namespace Attendance.Web.Helpers
{
    public static class PersianDateConverter
    {
        // =====================================================
        // Normalize Persian / Arabic Digits
        // =====================================================

        public static string ToEnglishDigits(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            var characters = value.ToCharArray();

            for (var index = 0;
                 index < characters.Length;
                 index++)
            {
                var character = characters[index];

                // Persian digits: ۰۱۲۳۴۵۶۷۸۹
                if (character >= '\u06F0' &&
                    character <= '\u06F9')
                {
                    characters[index] =
                        (char)('0' + character - '\u06F0');
                }

                // Arabic digits: ٠١٢٣٤٥٦٧٨٩
                else if (character >= '\u0660' &&
                         character <= '\u0669')
                {
                    characters[index] =
                        (char)('0' + character - '\u0660');
                }
            }

            return new string(characters);
        }


        // =====================================================
        // Convert English Digits to Persian
        // =====================================================

        public static string ToPersianDigits(string? value)
        {
            if (string.IsNullOrEmpty(value))
                return string.Empty;

            const string persianDigits = "۰۱۲۳۴۵۶۷۸۹";

            var characters =
                ToEnglishDigits(value).ToCharArray();

            for (var index = 0;
                 index < characters.Length;
                 index++)
            {
                if (characters[index] >= '0' &&
                    characters[index] <= '9')
                {
                    characters[index] =
                        persianDigits[
                            characters[index] - '0'];
                }
            }

            return new string(characters);
        }


        // =====================================================
        // Try Parse Shamsi Date
        // =====================================================

        public static bool TryParseShamsiToDate(
            string shamsi,
            out DateTime date)
        {
            date = default;

            if (string.IsNullOrWhiteSpace(shamsi))
                return false;

            var normalizedDate =
                ToEnglishDigits(shamsi).Trim();

            var parts = normalizedDate.Split('/');

            if (parts.Length != 3)
                return false;

            if (!int.TryParse(
                    parts[0],
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int y) ||

                !int.TryParse(
                    parts[1],
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int m) ||

                !int.TryParse(
                    parts[2],
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out int d))
            {
                return false;
            }

            try
            {
                var pc = new PersianCalendar();

                // Preserve existing session date convention.
                // ساعت ۱۲ ظهر مطابق ساختار قبلی پروژه

                date = pc.ToDateTime(
                    y,
                    m,
                    d,
                    12,
                    0,
                    0,
                    0);

                return true;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
        }


        // =====================================================
        // Parse Shamsi Date
        // =====================================================

        public static DateTime ParseShamsiToDate(
            string shamsi)
        {
            if (!TryParseShamsiToDate(shamsi, out var d))
            {
                throw new ArgumentException(
                    "Invalid shamsi date");
            }

            return d;
        }


        // =====================================================
        // Convert Gregorian Date to Shamsi
        // English Digits - Backward Compatible
        // =====================================================

        public static string ToShamsiString(
            DateTime? date)
        {
            if (!date.HasValue)
                return string.Empty;

            var pc = new PersianCalendar();

            var d = date.Value;

            var year = pc.GetYear(d);

            var month = pc.GetMonth(d);

            var day = pc.GetDayOfMonth(d);

            return string.Format(
                CultureInfo.InvariantCulture,
                "{0:0000}/{1:00}/{2:00}",
                year,
                month,
                day);
        }


        // =====================================================
        // Convert Gregorian Date to Shamsi
        // Persian Digits
        // =====================================================

        public static string ToShamsiPersianString(
            DateTime? date)
        {
            return ToPersianDigits(
                ToShamsiString(date));
        }


        // =====================================================
        // Shamsi Date and Time
        // English Digits
        // =====================================================

        public static string ToShamsiDateTimeString(
            DateTime? date)
        {
            if (!date.HasValue)
                return string.Empty;

            var shamsiDate =
                ToShamsiString(date);

            var time = date.Value.ToString(
                "HH:mm",
                CultureInfo.InvariantCulture);

            return $"{shamsiDate} - {time}";
        }


        // =====================================================
        // Shamsi Date and Time
        // Persian Digits
        // =====================================================

        public static string ToShamsiPersianDateTimeString(
            DateTime? date)
        {
            return ToPersianDigits(
                ToShamsiDateTimeString(date));
        }
    }
}

//namespace Attendance.Web.Helpers
//{
//    public static class PersianDateConverter
//    {
//        private static readonly PersianCalendar pc = new PersianCalendar();

//        public static bool TryParseShamsiToDate( string shamsi, out DateTime date)
//        {
//            date = default;

//            if (string.IsNullOrWhiteSpace(shamsi))
//                return false;

//            var parts = shamsi.Split('/');
//            if (parts.Length != 3)
//                return false;

//            if (!int.TryParse(parts[0], out int y) ||
//                !int.TryParse(parts[1], out int m) ||
//                !int.TryParse(parts[2], out int d))
//                return false;

//            try
//            {
//                // ⬅️ ساعت 12 ظهر (امن)
//                date = pc.ToDateTime(y, m, d, 12, 0, 0, 0);
//                return true;
//            }
//            catch
//            {
//                return false;
//            }
//        }

//        public static DateTime ParseShamsiToDate(string shamsi)
//        {
//            if (!TryParseShamsiToDate(shamsi, out var d))
//                throw new ArgumentException("Invalid shamsi date");

//            return d;
//        }

//        public static string ToShamsiString(DateTime? date)
//        {
//            if (!date.HasValue) return "";

//            var d = date.Value;
//            return $"{pc.GetYear(d):0000}/{pc.GetMonth(d):00}/{pc.GetDayOfMonth(d):00}";
//        }
//    }
//}
