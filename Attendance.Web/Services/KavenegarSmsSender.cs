using Kavenegar;
using Kavenegar.Core.Exceptions;
using Kavenegar.Core.Models.Enums;
using System.Text.Json;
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

            _template = config["Kavenegar:Template"] ?? "stdmgr";
        }

        public async Task SendAsync(string phoneNumber, string messageOrToken)
        {
            var receptor = NormalizeIranMobile(phoneNumber);
            var token = NormalizeToken(messageOrToken);

            var api = new KavenegarApi(_apiKey);

            try
            {
                // ✅ در KavenegarDotNetCore باید type از نوع enum باشد نه string
                var result = await Task.Run(() =>
                    api.VerifyLookup(
                        receptor,
                        token,
                        token2: null,
                        token3: null,
                        template: _template,
                        type: VerifyLookupType.Sms
                    )
                );

                // اگر خواستی برای دیباگ:
                // var first = result?.FirstOrDefault();
                // Console.WriteLine($"Lookup Status={first?.Status} MessageId={first?.Messageid} Statustext={first?.Statustext}");
            }
            catch (ApiException ex)
            {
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
            s = Regex.Replace(s, @"\D", "");

            if (s.StartsWith("0098")) s = "0" + s.Substring(4);
            else if (s.StartsWith("98")) s = "0" + s.Substring(2);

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
