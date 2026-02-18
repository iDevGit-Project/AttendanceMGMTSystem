using Kavenegar;
using Kavenegar.Core.Exceptions;
using System.Text.RegularExpressions;

namespace Attendance.Web.Services
{
    public class KavenegarSmsSender : ISmsSender
    {
        private readonly string _apiKey;
        private readonly string _template;

        public KavenegarSmsSender(IConfiguration config)
        {
            _apiKey = config["Kavenegar:ApiKey"]
                ?? throw new InvalidOperationException("Kavenegar:ApiKey is missing.");

            // نام الگوی اعتبارسنجی شما در پنل
            _template = config["Kavenegar:Template"] ?? "stdmgr";
        }

        public async Task SendAsync(string phoneNumber, string messageOrToken)
        {
            // در Lookup، متن پیام ارسال نمی‌کنیم؛ فقط token می‌فرستیم
            var receptor = NormalizeIranMobile(phoneNumber);
            var token = NormalizeToken(messageOrToken);

            var api = new KavenegarApi(_apiKey);

            try
            {
                // بعضی نسخه‌ها Async ندارند؛ پس با Task.Run اجرا می‌کنیم
                var result = await Task.Run(() =>
                    api.VerifyLookup(receptor, token, _template)
                );

                // اگر خواستی می‌تونی result[0].MessageId یا Status را لاگ کنی
            }
            catch (ApiException ex)
            {
                // خطاهای خود سرویس (مثل 418/424/426/431 و...)
                throw new Exception("خطا از سمت کاوه‌نگار: " + ex.Message, ex);
            }
            catch (HttpException ex)
            {
                throw new Exception("خطای اتصال به کاوه‌نگار: " + ex.Message, ex);
            }
        }

        private static string NormalizeIranMobile(string input)
        {
            var s = (input ?? "").Trim();
            s = ConvertFaDigitsToEn(s);

            // فقط عدد
            s = Regex.Replace(s, @"\D", "");

            // حالت‌های رایج:
            // 09xxxxxxxxx
            // 989xxxxxxxxx
            // 00989xxxxxxxxx
            if (s.StartsWith("0098")) s = "0" + s.Substring(4);
            else if (s.StartsWith("98")) s = "0" + s.Substring(2);

            return s;
        }

        private static string NormalizeToken(string input)
        {
            var s = (input ?? "").Trim();
            s = ConvertFaDigitsToEn(s);

            // توکن نباید space/newline/underscore داشته باشد (مستندات: خطای 431)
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
