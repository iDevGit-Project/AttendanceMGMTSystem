using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Attendance.Data.Services
{
    public class SMSSettings
    {
        public string Provider { get; set; } = "Kavenegar"; 
        public string ApiKey { get; set; } = "";
        public string Sender { get; set; } = "";
    }
}
