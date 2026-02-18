using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.VModels.Accounts
{
    public class OtpRequestViewModel
    {
        [Required(ErrorMessage = "شماره موبایل الزامی است.")]
        [Display(Name = "شماره موبایل")]
        [RegularExpression(@"^(\+98|0)?9\d{9}$", ErrorMessage = "شماره موبایل معتبر نیست. مثال: 09123456789")]
        public string PhoneNumber { get; set; } = "";

        public bool RememberMe { get; set; }

        public string? ReturnUrl { get; set; }
    }


    //public class OtpRequestViewModel
    //{
    //    [Required(ErrorMessage = "نام کاربری را وارد کنید.")]
    //    public string Username { get; set; } = "";
    //}
}
