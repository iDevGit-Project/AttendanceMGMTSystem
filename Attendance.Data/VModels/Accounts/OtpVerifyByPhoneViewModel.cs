using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.VModels.Accounts
{
    public class OtpVerifyByPhoneViewModel
    {
        [Required]
        public string PhoneNumber { get; set; } = "";

        [Required(ErrorMessage = "کد تایید الزامی است.")]
        [Display(Name = "کد تایید")]
        public string Code { get; set; } = "";

        public bool RememberMe { get; set; }

        public string? ReturnUrl { get; set; }
    }
}
