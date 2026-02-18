using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.VModels.Accounts
{
    public class OtpVerifyViewModel
    {
        [Required]
        public string Username { get; set; } = "";

        [Required(ErrorMessage = "کد تایید الزامی است.")]
        [StringLength(6, MinimumLength = 4, ErrorMessage = "کد تایید نامعتبر است.")]
        public string Code { get; set; } = "";

        public bool RememberMe { get; set; }
        public string? ReturnUrl { get; set; }
    }
}
