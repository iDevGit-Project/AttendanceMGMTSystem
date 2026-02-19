using PayamakCore.Dto;
using PayamakCore.Interface;
using System.Text.RegularExpressions;

namespace Attendance.Web.Services
{
    public class MelipayamakSmsSender : ISmsSender
    {
        private readonly IPayamakServices _payamak;
        private readonly IConfiguration _config;

        public MelipayamakSmsSender(IPayamakServices payamakServices, IConfiguration config)
        {
            _payamak = payamakServices;
            _config = config;
        }

        public async Task SendAsync(string phoneNumber, string messageOrToken)
        {
            var receptor = NormalizeIranMobile(phoneNumber);
            var token = NormalizeToken(messageOrToken);

            var username = _config["Melipayamak:UserName"]
                ?? throw new InvalidOperationException("Melipayamak:UserName is missing.");
            var password = _config["Melipayamak:Password"]
                ?? throw new InvalidOperationException("Melipayamak:Password is missing.");
            var from = _config["Melipayamak:From"]
                ?? throw new InvalidOperationException("Melipayamak:From is missing.");

            // متن پیام OTP (ساده، خدماتی، بدون کاراکترهای عجیب)
            var text = $"کد تایید ورود: {token}";

            var result = await _payamak.SendSms(new MessageDto
            {
                From = from,
                To = receptor,
                Text = text,
                username = username,
                password = password,
                IsFlash = false
            });

            // اگر ملی پیامک failure برگرداند:
            if (result == null || result.RetStatus != 1)
            {
                var msg = result?.StrRetStatus ?? "Unknown error from Melipayamak";
                throw new Exception("ارسال پیامک ناموفق بود: " + msg);
            }
        }

        private static string NormalizeIranMobile(string input)
        {
            var s = (input ?? "").Trim();
            s = ConvertFaDigitsToEn(s);
            s = Regex.Replace(s, @"\D", "");

            if (s.StartsWith("0098")) s = "0" + s.Substring(4);
            else if (s.StartsWith("98")) s = "0" + s.Substring(2);

            // اگر با 9 شروع شد (بدون 0)، اصلاحش کن
            if (s.Length == 10 && s.StartsWith("9")) s = "0" + s;

            return s;
        }

        private static string NormalizeToken(string input)
        {
            var s = (input ?? "").Trim();
            s = ConvertFaDigitsToEn(s);
            s = s.Replace(" ", "").Replace("\n", "").Replace("\r", "").Replace("_", "");
            return s;
        }

        private static string ConvertFaDigitsToEn(string s)
        {
            return s
                .Replace("۰", "0").Replace("۱", "1").Replace("۲", "2").Replace("۳", "3").Replace("۴", "4")
                .Replace("۵", "5").Replace("۶", "6").Replace("۷", "7").Replace("۸", "8").Replace("۹", "9");
        }
    }

}
