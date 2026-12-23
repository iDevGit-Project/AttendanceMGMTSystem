using Attendance.Data.Entities;
using Attendance.Web.Helpers;
using Attendance.Web.Services.DateTimes;
using QuestPDF.Drawing;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Globalization;
using System.Text;

namespace Attendance.Web.Services.Reports
{
    public sealed class SessionPdfService : ISessionPdfService
    {
        // =====================================================
        // Dependencies
        // =====================================================

        private readonly IWebHostEnvironment _environment;

        private readonly ILogger<SessionPdfService> _logger;

        private readonly IDateTimeService _dateTimeService;


        // =====================================================
        // Report Configuration
        // Attendance-PDF v1.2
        // Central DateTime Integration
        // =====================================================

        private const string ReportFontFamily =
            "AttendanceReportFont";

        private const long MaximumImageSize =
            5 * 1024 * 1024;

        private static readonly object FontLock = new();

        private static bool _fontRegistered;


        // =====================================================
        // Iran Time Zone
        // Windows / Linux Compatible
        // =====================================================

        //private static readonly Lazy<TimeZoneInfo> IranTimeZone =
        //    new(ResolveIranTimeZone);


        // =====================================================
        // Constructor
        // =====================================================

        public SessionPdfService(
            IWebHostEnvironment environment,
            ILogger<SessionPdfService> logger,
            IDateTimeService dateTimeService)
        {
            _environment = environment
                ?? throw new ArgumentNullException(
                    nameof(environment));

            _logger = logger
                ?? throw new ArgumentNullException(
                    nameof(logger));

            _dateTimeService = dateTimeService
                ?? throw new ArgumentNullException(
                    nameof(dateTimeService));
        }

        //public SessionPdfService(
        //    IWebHostEnvironment environment,
        //    ILogger<SessionPdfService> logger)
        //{
        //    _environment = environment;

        //    _logger = logger;
        //}


        // =====================================================
        // Generate PDF
        // =====================================================

        public byte[] GeneratePdf(AttendanceSession session)
        {
            ArgumentNullException.ThrowIfNull(session);

            EnsureFontRegistered();

            var sessionTitle = GetSessionTitle(session);

            var records = session.Records
                .OrderBy(x => x.Student?.LastName)
                .ThenBy(x => x.Student?.FirstName)
                .ToList();


            // =================================================
            // Attendance Statistics
            // =================================================

            var totalStudents = records.Count;

            var presentCount = records.Count(x =>
                Convert.ToInt32(x.Status) == 1);

            var absentCount = records.Count(x =>
                Convert.ToInt32(x.Status) == 2);

            var lateCount = records.Count(x =>
                Convert.ToInt32(x.Status) == 3);

            var excusedCount = records.Count(x =>
                Convert.ToInt32(x.Status) == 4);

            var unknownCount =
                totalStudents -
                presentCount -
                absentCount -
                lateCount -
                excusedCount;


            // =================================================
            // Iran Print Date / Time
            // Central Attendance-DateTime Service
            // =================================================

            var printDate = _dateTimeService.IranNow;

            var printDateTimeText =
                _dateTimeService.ToPersianDateTime(
                    printDate,
                    usePersianDigits: true);

            //var printDate = GetIranDateTime();

            //var printDateText =
            //    FormatPersianDate(printDate);

            //var printTimeText =
            //    ToPersianDigits(
            //        printDate.ToString(
            //            "HH:mm",
            //            CultureInfo.InvariantCulture));


            // =================================================
            // Session Information
            // =================================================

            var sessionDateText =
                session.Date.HasValue
                    ? _dateTimeService.ToPersianDate(
                        session.Date.Value,
                        usePersianDigits: true)
                    : "—";

            //var sessionDateText =
            //    session.Date.HasValue
            //        ? FormatPersianDate(session.Date.Value)
            //        : "—";

            var sessionStartTimeText =
                FormatSessionStartTime(session.StartAt);

            var sessionPeriodText =
                GetSessionPeriodText(
                    Convert.ToInt32(session.Period));

            var sessionLocationText =
                NormalizeText(session.Location);

            var sessionStatusText =
                session.DeletedAt.HasValue
                    ? "بایگانی‌شده"
                    : "فعال";

            var sessionStatusColor =
                session.DeletedAt.HasValue
                    ? "#B45309"
                    : "#15803D";

            var sessionIdText =
                ToPersianDigits(
                    session.Id.ToString(
                        CultureInfo.InvariantCulture));


            // =================================================
            // Create PDF Document
            // =================================================

            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    // =========================================
                    // Page Configuration
                    // =========================================

                    page.Size(PageSizes.A4);

                    page.Margin(25);

                    page.PageColor(Colors.White);

                    page.ContentFromRightToLeft();

                    page.DefaultTextStyle(style => style
                        .FontFamily(ReportFontFamily)
                        .FontSize(11)
                        .FontColor("#1E293B"));


                    // =========================================
                    // Header
                    // Repeated on all pages
                    // =========================================

                    page.Header()
                        .PaddingBottom(12)
                        .Column(column =>
                        {
                            column.Item()
                                .AlignCenter()
                                .Text(
                                    ToPersianDigits(sessionTitle))
                                .FontSize(18)
                                .FontColor("#0F172A")
                                .Bold();

                            column.Item()
                                .PaddingTop(5)
                                .AlignCenter()
                                .Text(
                                    "گزارش حضور و غیاب دانش‌آموزان")
                                .FontSize(11)
                                .FontColor("#64748B");

                            column.Item()
                                .PaddingTop(10)
                                .LineHorizontal(1)
                                .LineColor("#CBD5E1");
                        });


                    // =========================================
                    // Content
                    // =========================================

                    page.Content()
                        .Column(column =>
                        {
                            // =================================
                            // Session Information
                            // First page content
                            // =================================

                            column.Item()
                                .PaddingBottom(12)
                                .ShowEntire()
                                .Border(0.7f)
                                .BorderColor("#CBD5E1")
                                .Background("#F8FAFC")
                                .Padding(10)
                                .Column(info =>
                                {
                                    info.Item()
                                        .AlignCenter()
                                        .Text("اطلاعات تکمیلی جلسه")
                                        .FontSize(11)
                                        .FontColor("#334155")
                                        .Bold();

                                    info.Item()
                                        .PaddingVertical(7)
                                        .LineHorizontal(0.5f)
                                        .LineColor("#CBD5E1");


                                    // =========================
                                    // Information Row 1
                                    // =========================

                                    info.Item()
                                        .Row(row =>
                                        {
                                            row.RelativeItem()
                                                .Element(cell =>
                                                    SessionInfoItem(
                                                        cell,
                                                        "تاریخ برگزاری",
                                                        sessionDateText));

                                            row.RelativeItem()
                                                .Element(cell =>
                                                    SessionInfoItem(
                                                        cell,
                                                        "ساعت شروع",
                                                        sessionStartTimeText));
                                        });


                                    // =========================
                                    // Information Row 2
                                    // =========================

                                    info.Item()
                                        .PaddingTop(6)
                                        .Row(row =>
                                        {
                                            row.RelativeItem()
                                                .Element(cell =>
                                                    SessionInfoItem(
                                                        cell,
                                                        "نوبت برگزاری",
                                                        sessionPeriodText));

                                            row.RelativeItem()
                                                .Element(cell =>
                                                    SessionInfoItem(
                                                        cell,
                                                        "مکان برگزاری",
                                                        sessionLocationText));
                                        });


                                    // =========================
                                    // Information Row 3
                                    // =========================

                                    info.Item()
                                        .PaddingTop(6)
                                        .Row(row =>
                                        {
                                            row.RelativeItem()
                                                .Element(cell =>
                                                    SessionInfoItem(
                                                        cell,
                                                        "وضعیت جلسه",
                                                        sessionStatusText,
                                                        sessionStatusColor));

                                            row.RelativeItem()
                                                .Element(cell =>
                                                    SessionInfoItem(
                                                        cell,
                                                        "شناسه جلسه",
                                                        sessionIdText));
                                        });
                                });


                            // =================================
                            // Attendance Statistics
                            // First page content
                            // =================================

                            column.Item()
                                .PaddingBottom(15)
                                .ShowEntire()
                                .Column(statistics =>
                                {
                                    statistics.Item()
                                        .PaddingBottom(8)
                                        .AlignCenter()
                                        .Text(
                                            "خلاصه آماری حضور و غیاب")
                                        .FontSize(11)
                                        .FontColor("#334155")
                                        .Bold();

                                    statistics.Item()
                                        .Row(row =>
                                        {
                                            row.Spacing(4);


                                            // Total Students

                                            row.RelativeItem()
                                                .Element(cell =>
                                                    StatisticCard(
                                                        cell,
                                                        "تعداد کل",
                                                        totalStudents,
                                                        "#1E40AF",
                                                        "#EFF6FF",
                                                        "#BFDBFE"));


                                            // Present

                                            row.RelativeItem()
                                                .Element(cell =>
                                                    StatisticCard(
                                                        cell,
                                                        "حاضر",
                                                        presentCount,
                                                        "#166534",
                                                        "#F0FDF4",
                                                        "#BBF7D0"));


                                            // Excused

                                            row.RelativeItem()
                                                .Element(cell =>
                                                    StatisticCard(
                                                        cell,
                                                        "غیبت موجه",
                                                        excusedCount,
                                                        "#0369A1",
                                                        "#F0F9FF",
                                                        "#BAE6FD"));


                                            // Unexcused

                                            row.RelativeItem()
                                                .Element(cell =>
                                                    StatisticCard(
                                                        cell,
                                                        "غیبت غیرموجه",
                                                        absentCount,
                                                        "#B91C1C",
                                                        "#FEF2F2",
                                                        "#FECACA"));


                                            // Late

                                            row.RelativeItem()
                                                .Element(cell =>
                                                    StatisticCard(
                                                        cell,
                                                        "تأخیر",
                                                        lateCount,
                                                        "#C2410C",
                                                        "#FFF7ED",
                                                        "#FED7AA"));


                                            // Unknown

                                            row.RelativeItem()
                                                .Element(cell =>
                                                    StatisticCard(
                                                        cell,
                                                        "ثبت نشده",
                                                        unknownCount,
                                                        "#475569",
                                                        "#F8FAFC",
                                                        "#CBD5E1"));
                                        });
                                });


                            // =================================
                            // Empty Session
                            // =================================

                            if (records.Count == 0)
                            {
                                column.Item()
                                    .PaddingTop(15)
                                    .Border(0.7f)
                                    .BorderColor("#CBD5E1")
                                    .Background("#F8FAFC")
                                    .Padding(20)
                                    .AlignCenter()
                                    .Text(
                                        "هیچ دانش‌آموزی در این جلسه ثبت نشده است.")
                                    .FontSize(11)
                                    .FontColor("#64748B");

                                return;
                            }


                            // =================================
                            // Students Table
                            // =================================

                            column.Item()
                                .Table(table =>
                                {
                                    // =========================
                                    // Column Definitions
                                    // =========================

                                    table.ColumnsDefinition(columns =>
                                    {
                                        columns.ConstantColumn(45);

                                        columns.RelativeColumn(2.2f);

                                        columns.RelativeColumn(1);

                                        columns.RelativeColumn(1.7f);

                                        columns.RelativeColumn(1.5f);

                                        columns.RelativeColumn(1);
                                    });


                                    // =========================
                                    // Table Header
                                    // Repeated on all pages
                                    // =========================

                                    table.Header(header =>
                                    {
                                        header.Cell()
                                            .Element(HeaderCellStyle)
                                            .Text("تصویر");

                                        header.Cell()
                                            .Element(HeaderCellStyle)
                                            .Text("نام و نام خانوادگی");

                                        header.Cell()
                                            .Element(HeaderCellStyle)
                                            .Text("پایه تحصیلی");

                                        header.Cell()
                                            .Element(HeaderCellStyle)
                                            .Text("نام مدرسه");

                                        header.Cell()
                                            .Element(HeaderCellStyle)
                                            .Text("وضعیت حضور");

                                        header.Cell()
                                            .Element(HeaderCellStyle)
                                            .Text("مدت تأخیر (دقیقه)");
                                    });


                                    // =========================
                                    // Table Records
                                    // =========================

                                    var rowIndex = 0;

                                    foreach (var record in records)
                                    {
                                        var student = record.Student;

                                        string backgroundColor =
                                            rowIndex % 2 == 0
                                                ? "#FFFFFF"
                                                : "#F8FAFC";

                                        var statusCode =
                                            Convert.ToInt32(
                                                record.Status);

                                        var statusText =
                                            GetStatusText(statusCode);

                                        var statusColor =
                                            GetStatusColor(statusCode);

                                        var fullName = student == null
                                            ? "—"
                                            : $"{student.FirstName} {student.LastName}"
                                                .Trim();

                                        var grade = Convert.ToString(
                                            student?.Grade,
                                            CultureInfo.InvariantCulture);

                                        var lateMinutes =
                                            Convert.ToString(
                                                record.LateMinutes,
                                                CultureInfo.InvariantCulture);


                                        // =====================
                                        // Student Photo
                                        // =====================

                                        var photoBytes =
                                            GetStudentPhoto(
                                                student?.PhotoPath);

                                        var photoCell = table.Cell()
                                            .Element(cell =>
                                                BodyCellStyle(
                                                    cell,
                                                    backgroundColor));

                                        if (photoBytes != null)
                                        {
                                            photoCell
                                                .AlignCenter()
                                                .Width(32)
                                                .Height(32)
                                                .Image(photoBytes)
                                                .FitArea();
                                        }
                                        else
                                        {
                                            photoCell
                                                .AlignCenter()
                                                .Text("—");
                                        }


                                        // =====================
                                        // Student Full Name
                                        // =====================

                                        table.Cell()
                                            .Element(cell =>
                                                BodyCellStyle(
                                                    cell,
                                                    backgroundColor))
                                            .Text(
                                                NormalizeText(fullName));


                                        // =====================
                                        // Student Grade
                                        // =====================

                                        table.Cell()
                                            .Element(cell =>
                                                BodyCellStyle(
                                                    cell,
                                                    backgroundColor))
                                            .Text(
                                                NormalizeText(grade));


                                        // =====================
                                        // Student School
                                        // =====================

                                        table.Cell()
                                            .Element(cell =>
                                                BodyCellStyle(
                                                    cell,
                                                    backgroundColor))
                                            .Text(
                                                NormalizeText(
                                                    student?.SchoolName));


                                        // =====================
                                        // Attendance Status
                                        // =====================

                                        table.Cell()
                                            .Element(cell =>
                                                BodyCellStyle(
                                                    cell,
                                                    backgroundColor))
                                            .Text(statusText)
                                            .FontColor(statusColor)
                                            .Bold();


                                        // =====================
                                        // Late Minutes
                                        // =====================

                                        table.Cell()
                                            .Element(cell =>
                                                BodyCellStyle(
                                                    cell,
                                                    backgroundColor))
                                            .Text(
                                                statusCode == 3
                                                    ? NormalizeText(
                                                        lateMinutes)
                                                    : "—");

                                        rowIndex++;
                                    }
                                });
                        });


                    // =========================================
                    // Footer
                    // =========================================

                    page.Footer()
                        .PaddingTop(10)
                        .Column(column =>
                        {
                            column.Item()
                                .PaddingBottom(8)
                                .LineHorizontal(0.7f)
                                .LineColor("#CBD5E1");

                            column.Item()
                                .AlignCenter()
                                .Text(
                                    $"تاریخ و ساعت چاپ: {printDateTimeText}")
                                .FontSize(10)
                                .FontColor("#64748B");

                            column.Item()
                                .PaddingTop(4)
                                .AlignCenter()
                                .Text(text =>
                                {
                                    text.DefaultTextStyle(style =>
                                        style.FontSize(10));

                                    text.Span("صفحه ");

                                    text.CurrentPageNumber()
                                        .Format(FormatPageNumber);

                                    text.Span(" از ");

                                    text.TotalPages()
                                        .Format(FormatPageNumber);
                                });
                        });
                });
            });

            return document.GeneratePdf();
        }


        // =====================================================
        // Session Information Item
        // =====================================================

        private static void SessionInfoItem(
            IContainer container,
            string label,
            string value,
            string valueColor = "#1E293B")
        {
            container
                .PaddingHorizontal(5)
                .Text(text =>
                {
                    text.DefaultTextStyle(style =>
                        style.FontSize(10));

                    text.Span($"{label}: ")
                        .FontColor("#64748B");

                    text.Span(value)
                        .FontColor(valueColor)
                        .Bold();
                });
        }


        // =====================================================
        // Attendance Statistics Card
        // =====================================================

        private static void StatisticCard(
            IContainer container,
            string title,
            int value,
            string textColor,
            string backgroundColor,
            string borderColor)
        {
            container
                .Background(backgroundColor)
                .Border(0.7f)
                .BorderColor(borderColor)
                .MinHeight(62)
                .Padding(5)
                .AlignMiddle()
                .Column(column =>
                {
                    column.Item()
                        .AlignCenter()
                        .Text(title)
                        .FontSize(9)
                        .FontColor(textColor);

                    column.Item()
                        .PaddingTop(5)
                        .AlignCenter()
                        .Text(
                            ToPersianDigits(
                                value.ToString(
                                    CultureInfo.InvariantCulture)))
                        .FontSize(14)
                        .FontColor(textColor)
                        .Bold();
                });
        }


        // =====================================================
        // PDF File Name
        // Preserved from v1.0
        // =====================================================

        public string GetFileName(AttendanceSession session)
        {
            ArgumentNullException.ThrowIfNull(session);

            var title = GetSessionTitle(session);

            var invalidCharacters =
                Path.GetInvalidFileNameChars();

            var builder = new StringBuilder();

            foreach (var character in title)
            {
                if (invalidCharacters.Contains(character) ||
                    char.IsControl(character))
                {
                    builder.Append('-');
                }
                else
                {
                    builder.Append(character);
                }
            }

            var safeTitle = builder
                .ToString()
                .Trim()
                .TrimEnd('.');

            if (string.IsNullOrWhiteSpace(safeTitle))
            {
                safeTitle = $"Session-{session.Id}";
            }

            if (safeTitle.Length > 120)
            {
                safeTitle = safeTitle[..120]
                    .Trim()
                    .TrimEnd('.');
            }

            var reservedName = safeTitle
                .Split('.')[0]
                .Trim()
                .ToUpperInvariant();

            if (reservedName is
                "CON" or "PRN" or "AUX" or "NUL" or
                "COM1" or "COM2" or "COM3" or
                "COM4" or "COM5" or "COM6" or
                "COM7" or "COM8" or "COM9" or
                "LPT1" or "LPT2" or "LPT3" or
                "LPT4" or "LPT5" or "LPT6" or
                "LPT7" or "LPT8" or "LPT9")
            {
                safeTitle = $"Session-{safeTitle}";
            }

            return $"{safeTitle}.pdf";
        }


        // =====================================================
        // Session Title
        // =====================================================

        private static string GetSessionTitle(
            AttendanceSession session)
        {
            if (!string.IsNullOrWhiteSpace(session.Title))
            {
                return session.Title.Trim();
            }

            return $"گزارش جلسه {ToPersianDigits(session.Id.ToString())}";
        }


        // =====================================================
        // Table Header Style
        // =====================================================

        private static IContainer HeaderCellStyle(
            IContainer container)
        {
            return container
                .Background("#F1F5F9")
                .Border(0.5f)
                .BorderColor("#CBD5E1")
                .Padding(6)
                .AlignMiddle()
                .AlignCenter()
                .DefaultTextStyle(style => style
                    .Bold()
                    .FontSize(10));
        }


        // =====================================================
        // Table Body Style
        // =====================================================

        private static IContainer BodyCellStyle(
            IContainer container,
            string backgroundColor)
        {
            return container
                .Background(backgroundColor)
                .Border(0.5f)
                .BorderColor("#E2E8F0")
                .MinHeight(42)
                .Padding(4)
                .AlignMiddle()
                .AlignCenter();
        }


        // =====================================================
        // Attendance Status Text
        // =====================================================

        private static string GetStatusText(int status)
        {
            return status switch
            {
                1 => "حاضر",

                2 => "غیبت غیرموجه",

                3 => "تأخیر",

                4 => "غیبت موجه",

                _ => "ثبت نشده"
            };
        }


        // =====================================================
        // Attendance Status Color
        // =====================================================

        private static string GetStatusColor(int status)
        {
            return status switch
            {
                1 => "#15803D",

                2 => "#B91C1C",

                3 => "#D97706",

                4 => "#2563EB",

                _ => "#64748B"
            };
        }


        // =====================================================
        // Session Period
        // =====================================================

        private static string GetSessionPeriodText(
            int period)
        {
            return period switch
            {
                1 => "صبح",

                2 => "عصر",

                _ => "ثبت نشده"
            };
        }


        // =====================================================
        // Session Start Time
        // Supports common time property types
        // =====================================================

        private static string FormatSessionStartTime(
            object? startAt)
        {
            if (startAt == null)
            {
                return "—";
            }

            var formattedTime = startAt switch
            {
                TimeSpan timeSpan =>
                    timeSpan.ToString(
                        @"hh\:mm",
                        CultureInfo.InvariantCulture),

                TimeOnly timeOnly =>
                    timeOnly.ToString(
                        "HH:mm",
                        CultureInfo.InvariantCulture),

                DateTime dateTime =>
                    dateTime.ToString(
                        "HH:mm",
                        CultureInfo.InvariantCulture),

                DateTimeOffset dateTimeOffset =>
                    dateTimeOffset.ToString(
                        "HH:mm",
                        CultureInfo.InvariantCulture),

                _ => Convert.ToString(
                    startAt,
                    CultureInfo.InvariantCulture)
            };

            return NormalizeText(formattedTime);
        }


        // =====================================================
        // Resolve Iran Time Zone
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
                    return TimeZoneInfo.FindSystemTimeZoneById(
                        timeZoneId);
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
                "Iran time zone could not be resolved.");
        }


        // =====================================================
        // Get Current Iran Date / Time
        // =====================================================

        //private static DateTime GetIranDateTime()
        //{
        //    return TimeZoneInfo.ConvertTimeFromUtc(
        //        DateTime.UtcNow,
        //        IranTimeZone.Value);
        //}


        // =====================================================
        // Register Persian Font
        // Preserved from v1.0
        // =====================================================

        private void EnsureFontRegistered()
        {
            lock (FontLock)
            {
                if (_fontRegistered)
                {
                    return;
                }

                var fontDirectory = Path.Combine(
                    _environment.WebRootPath,
                    "fonts");

                var fontPath = Path.Combine(
                    fontDirectory,
                    "IRANYekanXFaNum-Regular.ttf");

                if (!File.Exists(fontPath))
                {
                    throw new FileNotFoundException(
                        "Attendance PDF report font was not found.",
                        fontPath);
                }

                using var fontStream =
                    File.OpenRead(fontPath);

                FontManager.RegisterFontWithCustomName(
                    ReportFontFamily,
                    fontStream);

                _fontRegistered = true;
            }
        }


        // =====================================================
        // Read Student Photo
        // Preserved from v1.0
        // =====================================================

        private byte[]? GetStudentPhoto(string? photoPath)
        {
            if (string.IsNullOrWhiteSpace(photoPath))
            {
                return null;
            }

            try
            {
                var normalizedPath = photoPath
                    .Trim()
                    .Replace('\\', '/');

                if (normalizedPath.StartsWith("~/"))
                {
                    normalizedPath =
                        normalizedPath[2..];
                }

                normalizedPath =
                    normalizedPath.TrimStart('/');

                if (!normalizedPath.StartsWith(
                        "uploads/students/",
                        StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                var allowedDirectory = Path.GetFullPath(
                    Path.Combine(
                        _environment.WebRootPath,
                        "uploads",
                        "students"))
                    .TrimEnd(
                        Path.DirectorySeparatorChar,
                        Path.AltDirectorySeparatorChar)
                    + Path.DirectorySeparatorChar;

                var physicalPath = Path.GetFullPath(
                    Path.Combine(
                        _environment.WebRootPath,
                        normalizedPath));

                if (!physicalPath.StartsWith(
                        allowedDirectory,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                var extension = Path.GetExtension(
                    physicalPath);

                if (!string.Equals(
                        extension,
                        ".jpg",
                        StringComparison.OrdinalIgnoreCase) &&

                    !string.Equals(
                        extension,
                        ".jpeg",
                        StringComparison.OrdinalIgnoreCase) &&

                    !string.Equals(
                        extension,
                        ".png",
                        StringComparison.OrdinalIgnoreCase))
                {
                    return null;
                }

                if (!File.Exists(physicalPath))
                {
                    return null;
                }

                var fileInfo = new FileInfo(
                    physicalPath);

                if (fileInfo.Length == 0 ||
                    fileInfo.Length > MaximumImageSize)
                {
                    return null;
                }

                var imageBytes =
                    File.ReadAllBytes(physicalPath);

                // Validate that QuestPDF can decode the image.
                using var image =
                    QuestPDF.Infrastructure.Image.FromBinaryData(
                        imageBytes);

                return imageBytes;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(
                    exception,
                    "Unable to load a student photo for PDF report.");

                return null;
            }
        }


        // =====================================================
        // Persian Date
        // =====================================================

        private static string FormatPersianDate(
            DateTime date)
        {
            var calendar = new PersianCalendar();

            var year = calendar.GetYear(date);

            var month = calendar.GetMonth(date);

            var day = calendar.GetDayOfMonth(date);

            return ToPersianDigits(
                $"{year:0000}/{month:00}/{day:00}");
        }


        // =====================================================
        // Persian Page Numbers
        // =====================================================

        private static string FormatPageNumber(
            int? pageNumber)
        {
            return pageNumber.HasValue
                ? ToPersianDigits(
                    pageNumber.Value.ToString(
                        CultureInfo.InvariantCulture))
                : "۰۰";
        }


        // =====================================================
        // Normalize Text
        // =====================================================

        private static string NormalizeText(
            string? value)
        {
            return string.IsNullOrWhiteSpace(value)
                ? "—"
                : ToPersianDigits(value.Trim());
        }


        // =====================================================
        // Convert Digits to Persian
        // Central PersianDateConverter Integration
        // =====================================================

        private static string ToPersianDigits(string value)
        {
            return PersianDateConverter.ToPersianDigits(value);
        }


        // =====================================================
        // Convert English Digits to Persian
        // =====================================================

        //private static string ToPersianDigits(string value)
        //{
        //    const string persianDigits = "۰۱۲۳۴۵۶۷۸۹";

        //    var characters = value.ToCharArray();

        //    for (var index = 0;
        //         index < characters.Length;
        //         index++)
        //    {
        //        if (characters[index] >= '0' &&
        //            characters[index] <= '9')
        //        {
        //            characters[index] =
        //                persianDigits[
        //                    characters[index] - '0'];
        //        }
        //    }

        //    return new string(characters);
        //}
    }

    //public sealed class SessionPdfService : ISessionPdfService
    //{
    //    // =====================================================
    //    // Dependencies
    //    // =====================================================

    //    private readonly IWebHostEnvironment _environment;

    //    private readonly ILogger<SessionPdfService> _logger;


    //    // =====================================================
    //    // Report Configuration
    //    // =====================================================

    //    private const string ReportFontFamily =
    //        "AttendanceReportFont";

    //    private const long MaximumImageSize =
    //        5 * 1024 * 1024;

    //    private static readonly object FontLock = new();

    //    private static bool _fontRegistered;


    //    // =====================================================
    //    // Constructor
    //    // =====================================================

    //    public SessionPdfService(
    //        IWebHostEnvironment environment,
    //        ILogger<SessionPdfService> logger)
    //    {
    //        _environment = environment;

    //        _logger = logger;
    //    }


    //    // =====================================================
    //    // Generate PDF
    //    // =====================================================

    //    public byte[] GeneratePdf(AttendanceSession session)
    //    {
    //        ArgumentNullException.ThrowIfNull(session);

    //        EnsureFontRegistered();

    //        var sessionTitle = GetSessionTitle(session);

    //        var records = session.Records
    //            .OrderBy(x => x.Student?.LastName)
    //            .ThenBy(x => x.Student?.FirstName)
    //            .ToList();

    //        var printDate = DateTime.Now;

    //        var printDateText =
    //            FormatPersianDate(printDate);

    //        var printTimeText =
    //            ToPersianDigits(
    //                printDate.ToString(
    //                    "HH:mm",
    //                    CultureInfo.InvariantCulture));

    //        var document = Document.Create(container =>
    //        {
    //            container.Page(page =>
    //            {
    //                // =========================================
    //                // Page Configuration
    //                // =========================================

    //                page.Size(PageSizes.A4);

    //                page.Margin(25);

    //                page.PageColor(Colors.White);

    //                page.ContentFromRightToLeft();

    //                page.DefaultTextStyle(style => style
    //                    .FontFamily(ReportFontFamily)
    //                    .FontSize(10)
    //                    .FontColor("#1E293B"));


    //                // =========================================
    //                // Header
    //                // =========================================

    //                page.Header()
    //                    .PaddingBottom(15)
    //                    .Column(column =>
    //                    {
    //                        column.Item()
    //                            .AlignCenter()
    //                            .Text(sessionTitle)
    //                            .FontSize(17)
    //                            .Bold();

    //                        column.Item()
    //                            .PaddingTop(5)
    //                            .AlignCenter()
    //                            .Text("گزارش حضور و غیاب دانش‌آموزان")
    //                            .FontSize(10)
    //                            .FontColor("#64748B");
    //                    });


    //                // =========================================
    //                // Content
    //                // =========================================

    //                page.Content()
    //                    .Column(column =>
    //                    {
    //                        if (records.Count == 0)
    //                        {
    //                            column.Item()
    //                                .Padding(20)
    //                                .AlignCenter()
    //                                .Text(
    //                                    "هیچ دانش‌آموزی در این جلسه ثبت نشده است.");

    //                            return;
    //                        }

    //                        column.Item()
    //                            .Table(table =>
    //                            {
    //                                // =========================
    //                                // Column Definitions
    //                                // =========================

    //                                table.ColumnsDefinition(columns =>
    //                                {
    //                                    columns.ConstantColumn(45);

    //                                    columns.RelativeColumn(2.2f);

    //                                    columns.RelativeColumn(1);

    //                                    columns.RelativeColumn(1.7f);

    //                                    columns.RelativeColumn(1.5f);

    //                                    columns.RelativeColumn(1);
    //                                });


    //                                // =========================
    //                                // Table Header
    //                                // =========================

    //                                table.Header(header =>
    //                                {
    //                                    header.Cell()
    //                                        .Element(HeaderCellStyle)
    //                                        .Text("تصویر");

    //                                    header.Cell()
    //                                        .Element(HeaderCellStyle)
    //                                        .Text("نام و نام خانوادگی");

    //                                    header.Cell()
    //                                        .Element(HeaderCellStyle)
    //                                        .Text("پایه تحصیلی");

    //                                    header.Cell()
    //                                        .Element(HeaderCellStyle)
    //                                        .Text("نام مدرسه");

    //                                    header.Cell()
    //                                        .Element(HeaderCellStyle)
    //                                        .Text("وضعیت حضور");

    //                                    header.Cell()
    //                                        .Element(HeaderCellStyle)
    //                                        .Text("مدت تأخیر (دقیقه)");
    //                                });


    //                                // =========================
    //                                // Table Records
    //                                // =========================

    //                                var rowIndex = 0;

    //                                foreach (var record in records)
    //                                {
    //                                    var student = record.Student;

    //                                    string backgroundColor =
    //                                        rowIndex % 2 == 0
    //                                            ? "#FFFFFF"
    //                                            : "#F8FAFC";

    //                                    var statusCode =
    //                                        Convert.ToInt32(record.Status);

    //                                    var statusText =
    //                                        GetStatusText(statusCode);

    //                                    var statusColor =
    //                                        GetStatusColor(statusCode);

    //                                    var fullName = student == null
    //                                        ? "—"
    //                                        : $"{student.FirstName} {student.LastName}"
    //                                            .Trim();

    //                                    var grade = Convert.ToString(
    //                                        student?.Grade,
    //                                        CultureInfo.InvariantCulture);

    //                                    var lateMinutes =
    //                                        Convert.ToString(
    //                                            record.LateMinutes,
    //                                            CultureInfo.InvariantCulture);


    //                                    // =====================
    //                                    // Student Photo
    //                                    // =====================

    //                                    var photoBytes =
    //                                        GetStudentPhoto(
    //                                            student?.PhotoPath);

    //                                    var photoCell = table.Cell()
    //                                        .Element(cell =>
    //                                            BodyCellStyle(
    //                                                cell,
    //                                                backgroundColor));

    //                                    if (photoBytes != null)
    //                                    {
    //                                        photoCell
    //                                            .AlignCenter()
    //                                            .Width(32)
    //                                            .Height(32)
    //                                            .Image(photoBytes)
    //                                            .FitArea();
    //                                    }
    //                                    else
    //                                    {
    //                                        photoCell
    //                                            .AlignCenter()
    //                                            .Text("—");
    //                                    }


    //                                    // =====================
    //                                    // Student Full Name
    //                                    // =====================

    //                                    table.Cell()
    //                                        .Element(cell =>
    //                                            BodyCellStyle(
    //                                                cell,
    //                                                backgroundColor))
    //                                        .Text(
    //                                            NormalizeText(fullName));


    //                                    // =====================
    //                                    // Student Grade
    //                                    // =====================

    //                                    table.Cell()
    //                                        .Element(cell =>
    //                                            BodyCellStyle(
    //                                                cell,
    //                                                backgroundColor))
    //                                        .Text(
    //                                            NormalizeText(grade));


    //                                    // =====================
    //                                    // Student School
    //                                    // =====================

    //                                    table.Cell()
    //                                        .Element(cell =>
    //                                            BodyCellStyle(
    //                                                cell,
    //                                                backgroundColor))
    //                                        .Text(
    //                                            NormalizeText(
    //                                                student?.SchoolName));


    //                                    // =====================
    //                                    // Attendance Status
    //                                    // =====================

    //                                    table.Cell()
    //                                        .Element(cell =>
    //                                            BodyCellStyle(
    //                                                cell,
    //                                                backgroundColor))
    //                                        .Text(statusText)
    //                                        .FontColor(statusColor)
    //                                        .Bold();


    //                                    // =====================
    //                                    // Late Minutes
    //                                    // =====================

    //                                    table.Cell()
    //                                        .Element(cell =>
    //                                            BodyCellStyle(
    //                                                cell,
    //                                                backgroundColor))
    //                                        .Text(
    //                                            statusCode == 3
    //                                                ? NormalizeText(lateMinutes)
    //                                                : "—");

    //                                    rowIndex++;
    //                                }
    //                            });
    //                    });


    //                // =========================================
    //                // Footer
    //                // =========================================

    //                page.Footer()
    //                    .PaddingTop(10)
    //                    .Column(column =>
    //                    {
    //                        column.Item()
    //                            .AlignCenter()
    //                            .Text(
    //                                $"تاریخ و ساعت چاپ: {printDateText} - {printTimeText}")
    //                            .FontSize(9)
    //                            .FontColor("#64748B");

    //                        column.Item()
    //                            .PaddingTop(4)
    //                            .AlignCenter()
    //                            .Text(text =>
    //                            {
    //                                text.Span("صفحه ");

    //                                text.CurrentPageNumber()
    //                                    .Format(FormatPageNumber);

    //                                text.Span(" از ");

    //                                text.TotalPages()
    //                                    .Format(FormatPageNumber);
    //                            });
    //                    });
    //            });
    //        });

    //        return document.GeneratePdf();
    //    }


    //    // =====================================================
    //    // PDF File Name
    //    // =====================================================

    //    public string GetFileName(AttendanceSession session)
    //    {
    //        ArgumentNullException.ThrowIfNull(session);

    //        var title = GetSessionTitle(session);

    //        var invalidCharacters =
    //            Path.GetInvalidFileNameChars();

    //        var builder = new StringBuilder();

    //        foreach (var character in title)
    //        {
    //            if (invalidCharacters.Contains(character) ||
    //                char.IsControl(character))
    //            {
    //                builder.Append('-');
    //            }
    //            else
    //            {
    //                builder.Append(character);
    //            }
    //        }

    //        var safeTitle = builder
    //            .ToString()
    //            .Trim()
    //            .TrimEnd('.');

    //        if (string.IsNullOrWhiteSpace(safeTitle))
    //        {
    //            safeTitle = $"Session-{session.Id}";
    //        }

    //        if (safeTitle.Length > 120)
    //        {
    //            safeTitle = safeTitle[..120]
    //                .Trim()
    //                .TrimEnd('.');
    //        }

    //        var reservedName = safeTitle
    //            .Split('.')[0]
    //            .Trim()
    //            .ToUpperInvariant();

    //        if (reservedName is
    //            "CON" or "PRN" or "AUX" or "NUL" or
    //            "COM1" or "COM2" or "COM3" or
    //            "COM4" or "COM5" or "COM6" or
    //            "COM7" or "COM8" or "COM9" or
    //            "LPT1" or "LPT2" or "LPT3" or
    //            "LPT4" or "LPT5" or "LPT6" or
    //            "LPT7" or "LPT8" or "LPT9")
    //        {
    //            safeTitle = $"Session-{safeTitle}";
    //        }

    //        return $"{safeTitle}.pdf";
    //    }


    //    // =====================================================
    //    // Session Title
    //    // =====================================================

    //    private static string GetSessionTitle(
    //        AttendanceSession session)
    //    {
    //        if (!string.IsNullOrWhiteSpace(session.Title))
    //        {
    //            return session.Title.Trim();
    //        }

    //        return $"گزارش جلسه {ToPersianDigits(session.Id.ToString())}";
    //    }


    //    // =====================================================
    //    // Table Header Style
    //    // =====================================================

    //    private static IContainer HeaderCellStyle(
    //        IContainer container)
    //    {
    //        return container
    //            .Background("#F1F5F9")
    //            .Border(0.5f)
    //            .BorderColor("#CBD5E1")
    //            .Padding(6)
    //            .AlignMiddle()
    //            .AlignCenter()
    //            .DefaultTextStyle(style => style
    //                .Bold()
    //                .FontSize(9));
    //    }


    //    // =====================================================
    //    // Table Body Style
    //    // =====================================================

    //    private static IContainer BodyCellStyle(
    //        IContainer container,
    //        string backgroundColor)
    //    {
    //        return container
    //            .Background(backgroundColor)
    //            .Border(0.5f)
    //            .BorderColor("#E2E8F0")
    //            .MinHeight(42)
    //            .Padding(4)
    //            .AlignMiddle()
    //            .AlignCenter();
    //    }


    //    // =====================================================
    //    // Attendance Status Text
    //    // =====================================================

    //    private static string GetStatusText(int status)
    //    {
    //        return status switch
    //        {
    //            1 => "حاضر",

    //            2 => "غیبت غیرموجه",

    //            3 => "تأخیر",

    //            4 => "غیبت موجه",

    //            _ => "ثبت نشده"
    //        };
    //    }


    //    // =====================================================
    //    // Attendance Status Color
    //    // =====================================================

    //    private static string GetStatusColor(int status)
    //    {
    //        return status switch
    //        {
    //            1 => "#15803D",

    //            2 => "#B91C1C",

    //            3 => "#D97706",

    //            4 => "#2563EB",

    //            _ => "#64748B"
    //        };
    //    }


    //    // =====================================================
    //    // Register Persian Font
    //    // =====================================================

    //    private void EnsureFontRegistered()
    //    {
    //        lock (FontLock)
    //        {
    //            if (_fontRegistered)
    //            {
    //                return;
    //            }

    //            var fontDirectory = Path.Combine(
    //                _environment.WebRootPath,
    //                "fonts");

    //            var fontPath = Path.Combine(
    //                fontDirectory,
    //                "IRANYekanXFaNum-Regular.ttf");

    //            if (!File.Exists(fontPath))
    //            {
    //                throw new FileNotFoundException(
    //                    "Attendance PDF report font was not found.",
    //                    fontPath);
    //            }

    //            using var fontStream =
    //                File.OpenRead(fontPath);

    //            FontManager.RegisterFontWithCustomName(
    //                ReportFontFamily,
    //                fontStream);

    //            _fontRegistered = true;
    //        }
    //    }


    //    // =====================================================
    //    // Read Student Photo
    //    // =====================================================

    //    private byte[]? GetStudentPhoto(string? photoPath)
    //    {
    //        if (string.IsNullOrWhiteSpace(photoPath))
    //        {
    //            return null;
    //        }

    //        try
    //        {
    //            var normalizedPath = photoPath
    //                .Trim()
    //                .Replace('\\', '/');

    //            if (normalizedPath.StartsWith("~/"))
    //            {
    //                normalizedPath =
    //                    normalizedPath[2..];
    //            }

    //            normalizedPath =
    //                normalizedPath.TrimStart('/');

    //            if (!normalizedPath.StartsWith(
    //                    "uploads/students/",
    //                    StringComparison.OrdinalIgnoreCase))
    //            {
    //                return null;
    //            }

    //            var allowedDirectory = Path.GetFullPath(
    //                Path.Combine(
    //                    _environment.WebRootPath,
    //                    "uploads",
    //                    "students"))
    //                .TrimEnd(
    //                    Path.DirectorySeparatorChar,
    //                    Path.AltDirectorySeparatorChar)
    //                + Path.DirectorySeparatorChar;

    //            var physicalPath = Path.GetFullPath(
    //                Path.Combine(
    //                    _environment.WebRootPath,
    //                    normalizedPath));

    //            if (!physicalPath.StartsWith(
    //                    allowedDirectory,
    //                    StringComparison.OrdinalIgnoreCase))
    //            {
    //                return null;
    //            }

    //            var extension = Path.GetExtension(
    //                physicalPath);

    //            if (!string.Equals(
    //                    extension,
    //                    ".jpg",
    //                    StringComparison.OrdinalIgnoreCase) &&

    //                !string.Equals(
    //                    extension,
    //                    ".jpeg",
    //                    StringComparison.OrdinalIgnoreCase) &&

    //                !string.Equals(
    //                    extension,
    //                    ".png",
    //                    StringComparison.OrdinalIgnoreCase))
    //            {
    //                return null;
    //            }

    //            if (!File.Exists(physicalPath))
    //            {
    //                return null;
    //            }

    //            var fileInfo = new FileInfo(
    //                physicalPath);

    //            if (fileInfo.Length == 0 ||
    //                fileInfo.Length > MaximumImageSize)
    //            {
    //                return null;
    //            }

    //            var imageBytes =
    //                File.ReadAllBytes(physicalPath);

    //            // Validate that QuestPDF can decode the image.
    //            using var image =
    //                QuestPDF.Infrastructure.Image.FromBinaryData(
    //                    imageBytes);

    //            return imageBytes;
    //        }
    //        catch (Exception exception)
    //        {
    //            _logger.LogWarning(
    //                exception,
    //                "Unable to load a student photo for PDF report.");

    //            return null;
    //        }
    //    }


    //    // =====================================================
    //    // Persian Date
    //    // =====================================================

    //    private static string FormatPersianDate(
    //        DateTime date)
    //    {
    //        var calendar = new PersianCalendar();

    //        var year = calendar.GetYear(date);

    //        var month = calendar.GetMonth(date);

    //        var day = calendar.GetDayOfMonth(date);

    //        return ToPersianDigits(
    //            $"{year:0000}/{month:00}/{day:00}");
    //    }


    //    // =====================================================
    //    // Persian Page Numbers
    //    // =====================================================

    //    private static string FormatPageNumber(
    //        int? pageNumber)
    //    {
    //        return pageNumber.HasValue
    //            ? ToPersianDigits(
    //                pageNumber.Value.ToString(
    //                    CultureInfo.InvariantCulture))
    //            : "۰۰";
    //    }


    //    // =====================================================
    //    // Normalize Text
    //    // =====================================================

    //    private static string NormalizeText(
    //        string? value)
    //    {
    //        return string.IsNullOrWhiteSpace(value)
    //            ? "—"
    //            : ToPersianDigits(value.Trim());
    //    }


    //    // =====================================================
    //    // Convert English Digits to Persian
    //    // =====================================================

    //    private static string ToPersianDigits(
    //        string value)
    //    {
    //        const string persianDigits = "۰۱۲۳۴۵۶۷۸۹";

    //        var characters = value.ToCharArray();

    //        for (var index = 0;
    //             index < characters.Length;
    //             index++)
    //        {
    //            if (characters[index] >= '0' &&
    //                characters[index] <= '9')
    //            {
    //                characters[index] =
    //                    persianDigits[
    //                        characters[index] - '0'];
    //            }
    //        }

    //        return new string(characters);
    //    }
    //}
}
