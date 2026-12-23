using Attendance.Web.Helpers;
using System;

namespace Attendance.Web.Services.DateTimes
{
    public sealed class DateTimeService : IDateTimeService
    {
        // =====================================================
        // Dependencies
        // =====================================================

        private readonly TimeProvider _timeProvider;

        private static readonly Lazy<TimeZoneInfo>
            _iranTimeZone = new(ResolveIranTimeZone);


        // =====================================================
        // Constructor
        // =====================================================

        public DateTimeService(TimeProvider timeProvider)
        {
            _timeProvider = timeProvider
                ?? throw new ArgumentNullException(
                    nameof(timeProvider));
        }


        // =====================================================
        // Iran Time Zone
        // =====================================================

        public TimeZoneInfo IranTimeZone
            => _iranTimeZone.Value;


        // =====================================================
        // UTC Date / Time
        // =====================================================

        public DateTimeOffset UtcNowOffset
            => _timeProvider.GetUtcNow();

        public DateTime UtcNow
            => UtcNowOffset.UtcDateTime;


        // =====================================================
        // Iran Date / Time
        // =====================================================

        public DateTimeOffset IranNowOffset
            => TimeZoneInfo.ConvertTime(
                UtcNowOffset,
                IranTimeZone);

        public DateTime IranNow
            => IranNowOffset.DateTime;

        public DateTime IranToday
            => IranNow.Date;


        // =====================================================
        // Convert UTC DateTime to Iran
        // =====================================================

        public DateTime ConvertUtcToIran(
            DateTime utcDateTime)
        {
            if (utcDateTime.Kind != DateTimeKind.Utc)
            {
                throw new ArgumentException(
                    "The supplied DateTime must have UTC Kind.",
                    nameof(utcDateTime));
            }

            return TimeZoneInfo.ConvertTimeFromUtc(
                utcDateTime,
                IranTimeZone);
        }


        // =====================================================
        // Convert DateTimeOffset to Iran
        // =====================================================

        public DateTimeOffset ConvertUtcToIran(
            DateTimeOffset dateTimeOffset)
        {
            return TimeZoneInfo.ConvertTime(
                dateTimeOffset,
                IranTimeZone);
        }


        // =====================================================
        // Convert Iran Local DateTime to UTC
        // =====================================================

        public DateTime ConvertIranToUtc(
            DateTime iranDateTime)
        {
            if (iranDateTime.Kind != DateTimeKind.Unspecified)
            {
                throw new ArgumentException(
                    "Iran local DateTime must have Unspecified Kind.",
                    nameof(iranDateTime));
            }

            if (IranTimeZone.IsInvalidTime(iranDateTime))
            {
                throw new ArgumentException(
                    "The supplied Iran local time is invalid.",
                    nameof(iranDateTime));
            }

            if (IranTimeZone.IsAmbiguousTime(iranDateTime))
            {
                throw new ArgumentException(
                    "The supplied Iran local time is ambiguous.",
                    nameof(iranDateTime));
            }

            return TimeZoneInfo.ConvertTimeToUtc(
                iranDateTime,
                IranTimeZone);
        }


        // =====================================================
        // Persian Date Parsing
        // =====================================================

        public bool TryParsePersianDate(
            string? value,
            out DateTime date)
        {
            date = default;

            if (string.IsNullOrWhiteSpace(value))
                return false;

            return PersianDateConverter
                .TryParseShamsiToDate(value, out date);
        }


        // =====================================================
        // Persian Date Formatting
        // =====================================================

        public string ToPersianDate(
            DateTime? date,
            bool usePersianDigits = false)
        {
            return usePersianDigits

                ? PersianDateConverter
                    .ToShamsiPersianString(date)

                : PersianDateConverter
                    .ToShamsiString(date);
        }


        // =====================================================
        // Persian DateTime Formatting
        // =====================================================

        public string ToPersianDateTime(
            DateTime? date,
            bool usePersianDigits = false)
        {
            return usePersianDigits

                ? PersianDateConverter
                    .ToShamsiPersianDateTimeString(date)

                : PersianDateConverter
                    .ToShamsiDateTimeString(date);
        }


        // =====================================================
        // English Digits
        // =====================================================

        public string ToEnglishDigits(string? value)
        {
            return PersianDateConverter
                .ToEnglishDigits(value);
        }


        // =====================================================
        // Persian Digits
        // =====================================================

        public string ToPersianDigits(string? value)
        {
            return PersianDateConverter
                .ToPersianDigits(value);
        }


        // =====================================================
        // Resolve Iran Time Zone
        // Windows / Linux Compatible
        // =====================================================

        private static TimeZoneInfo ResolveIranTimeZone()
        {
            string[] timeZoneIds =
            {
                "Iran Standard Time",
                "Asia/Tehran"
            };

            foreach (var timeZoneId in timeZoneIds)
            {
                try
                {
                    return TimeZoneInfo
                        .FindSystemTimeZoneById(timeZoneId);
                }
                catch (TimeZoneNotFoundException)
                {
                    // Try the next time zone identifier.
                }
                catch (InvalidTimeZoneException)
                {
                    // Try the next time zone identifier.
                }
            }

            throw new TimeZoneNotFoundException(
                "Iran time zone could not be resolved. " +
                "Expected Iran Standard Time or Asia/Tehran.");
        }
    }
}
