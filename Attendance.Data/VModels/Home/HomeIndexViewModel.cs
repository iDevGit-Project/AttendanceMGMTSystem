using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.VModels.Home
{
    public class HomeIndexViewModel
    {
        public List<StudentBirthdayViewModel> Birthdays { get; set; } = new();
    }

    public class StudentBirthdayViewModel
    {
        public int Id { get; set; }

        public string FirstName { get; set; } = "";

        public string LastName { get; set; } = "";

        public string FullName { get; set; } = "";

        public string Photo { get; set; } = "";

        // تاریخ تولد اصلی میلادی
        public DateTime BirthDate { get; set; }

        // تاریخ تولد شمسی کامل
        // مثال: 1389/07/19
        public string BirthDateShamsi { get; set; } = "";

        // سال تولد شمسی
        public int BirthYear { get; set; }

        // ماه تولد شمسی
        public int BirthMonth { get; set; }

        // روز تولد شمسی
        public int BirthDay { get; set; }

        // سن فعلی دانش‌آموز
        public int Age { get; set; }
    }
}
