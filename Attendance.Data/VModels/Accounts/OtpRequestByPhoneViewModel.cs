using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.VModels.Accounts
{
    public class OtpRequestByPhoneViewModel
    {
        [Required(ErrorMessage = "شماره موبایل الزامی است.")]
        [Display(Name = "شماره موبایل")]
        public string PhoneNumber { get; set; } = "";
    }
}
