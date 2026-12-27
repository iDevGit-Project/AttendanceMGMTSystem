using Attendance.Data.Conext;
using Attendance.Data.VModels.Home;
using Attendance.Web.Models;
using Attendance.Web.Services.DateTimes;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Diagnostics;
using System.Globalization;

namespace Attendance.Web.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly ApplicationDbContext _db;
        private readonly IDateTimeService _dateTimeService;

        public HomeController(ILogger<HomeController> logger, IDateTimeService dateTimeService, ApplicationDbContext db)
        {
            _logger = logger;
            _db = db;
            _dateTimeService = dateTimeService;
        }

        public async Task<IActionResult> Index()
        {
            // =====================================================
            // دریافت فقط اطلاعات مورد نیاز برای تقویم تولد
            // =====================================================
            var students = await _db.Students
                .AsNoTracking()
                .Where(s => s.IsActive)
                .Where(s => s.BirthDate != null)
                .Select(s => new
                {
                    s.Id,
                    s.FirstName,
                    s.LastName,
                    s.PhotoPath,
                    s.BirthDate
                })
                .ToListAsync();


            // =====================================================
            // تقویم فارسی برای استخراج سال / ماه / روز تولد
            // =====================================================
            var persianCalendar = new PersianCalendar();

            //var today = DateTime.Today;
            var today = _dateTimeService.IranToday;

            // =====================================================
            // ساخت اطلاعات تولد دانش‌آموزان
            // =====================================================
            var birthdays = students
                .Where(s => s.BirthDate.HasValue)
                .Select(s =>
                {
                    var birthDate = s.BirthDate!.Value.Date;

                    int birthYear =
                        persianCalendar.GetYear(birthDate);

                    int birthMonth =
                        persianCalendar.GetMonth(birthDate);

                    int birthDay =
                        persianCalendar.GetDayOfMonth(birthDate);


                    // =============================================
                    // محاسبه دقیق سن فعلی
                    // =============================================
                    int age = today.Year - birthDate.Year;

                    if (birthDate.Date > today.AddYears(-age))
                    {
                        age--;
                    }

                    if (age < 0)
                    {
                        age = 0;
                    }


                    return new StudentBirthdayViewModel
                    {
                        Id = s.Id,

                        FirstName = s.FirstName ?? "",

                        LastName = s.LastName ?? "",

                        FullName =
                            $"{s.FirstName ?? ""} {s.LastName ?? ""}".Trim(),

                        Photo =
                            string.IsNullOrWhiteSpace(s.PhotoPath)
                                ? "/uploads/students/default.png"
                                : s.PhotoPath,

                        BirthDate = birthDate,

                        BirthDateShamsi =
                            $"{birthYear:0000}/{birthMonth:00}/{birthDay:00}",

                        BirthYear = birthYear,

                        BirthMonth = birthMonth,

                        BirthDay = birthDay,

                        Age = age
                    };
                })
                .OrderBy(x => x.BirthMonth)
                .ThenBy(x => x.BirthDay)
                .ThenBy(x => x.LastName)
                .ThenBy(x => x.FirstName)
                .ToList();


            // =====================================================
            // ViewModel صفحه اصلی
            // =====================================================
            var vm = new HomeIndexViewModel
            {
                Birthdays = birthdays
            };


            return View(vm);
        }


        public IActionResult Privacy()
        {
            return View();
        }


        [ResponseCache(
            Duration = 0,
            Location = ResponseCacheLocation.None,
            NoStore = true)]
        public IActionResult Error()
        {
            return View(
                new ErrorViewModel
                {
                    RequestId =
                        Activity.Current?.Id ??
                        HttpContext.TraceIdentifier
                });
        }
    }
}
