namespace Attendance.Web.Services.DateTimes
{
    public interface IDateTimeService
    {
        // =====================================================
        // Current Date / Time
        // =====================================================

        DateTime UtcNow { get; }

        DateTimeOffset UtcNowOffset { get; }

        DateTime IranNow { get; }

        DateTimeOffset IranNowOffset { get; }

        DateTime IranToday { get; }

        TimeZoneInfo IranTimeZone { get; }


        // =====================================================
        // Time Zone Conversion
        // =====================================================

        DateTime ConvertUtcToIran(DateTime utcDateTime);

        DateTimeOffset ConvertUtcToIran(
            DateTimeOffset dateTimeOffset);

        DateTime ConvertIranToUtc(DateTime iranDateTime);


        // =====================================================
        // Persian Date Conversion
        // =====================================================

        bool TryParsePersianDate(
            string? value,
            out DateTime date);

        string ToPersianDate(
            DateTime? date,
            bool usePersianDigits = false);

        string ToPersianDateTime(
            DateTime? date,
            bool usePersianDigits = false);


        // =====================================================
        // Digit Conversion
        // =====================================================

        string ToEnglishDigits(string? value);

        string ToPersianDigits(string? value);
    }
}