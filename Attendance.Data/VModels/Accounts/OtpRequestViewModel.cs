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
        [Required(ErrorMessage = "نام کاربری را وارد کنید.")]
        public string Username { get; set; } = "";
    }
}
