using Kavenegar;
using Kavenegar.Core.Exceptions;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Attendance.Web.Services
{
    //public class KavenegarSmsSender : ISmsSender
    //{
    //    private readonly ILogger<KavenegarSmsSender> _logger;
    //    private readonly string _apiKey;
    //    private readonly string _template;

    //    public KavenegarSmsSender(IConfiguration config, ILogger<KavenegarSmsSender> logger)
    //    {
    //        _logger = logger;

    //        _apiKey = config["Kavenegar:ApiKey"]
    //            ?? throw new InvalidOperationException("Kavenegar:ApiKey is missing.");

    //        // نام الگوی اعتبارسنجی داخل پنل (مثلاً stdmgr)
    //        _template = config["Kavenegar:Template"] ?? "stdmgr";
    //    }

    //    public async Task SendAsync(string phoneNumber, string messageOrToken)
    //    {
    //        var receptor = NormalizeIranMobile(phoneNumber);
    //        var token = NormalizeToken(messageOrToken);

    //        // نکته: طبق مستندات token نباید space/newline/underline داشته باشد. 7
    //        if (string.IsNullOrWhiteSpace(receptor) || receptor.Length < 10)
    //            throw new ArgumentException("شماره موبایل نامعتبر است.", nameof(phoneNumber));

    //        if (string.IsNullOrWhiteSpace(token))
    //            throw new ArgumentException("توکن/کد نامعتبر است.", nameof(messageOrToken));

    //        var api = new KavenegarApi(_apiKey);

    //        // Retry خیلی کوتاه برای اختلال شبکه/timeout
    //        const int maxRetry = 2;
    //        for (int attempt = 0; attempt <= maxRetry; attempt++)
    //        {
    //            try
    //            {
    //                // در مستندات: template اجباری است و type اختیاری (پیش‌فرض sms). 8
    //                // این overload در اکثر نسخه‌ها موجود است:
    //                var result = await Task.Run(() =>
    //                    api.VerifyLookup(receptor, token, _template, type: "sms")
    //                );

    //                // نتیجه را لاگ کن تا بفهمیم واقعاً درخواست ثبت شده یا نه
    //                // (entries[0].messageid برای Status استفاده می‌شود) 9
    //                var entry = result?.FirstOrDefault();
    //                if (entry == null)
    //                {
    //                    _logger.LogWarning("Kavenegar VerifyLookup returned no entries. receptor={Receptor}, template={Template}",
    //                        receptor, _template);
    //                    return;
    //                }

    //                _logger.LogInformation(
    //                    "Kavenegar VerifyLookup OK. receptor={Receptor}, template={Template}, messageid={MessageId}, status={Status}, statustext={StatusText}",
    //                    entry.Receptor, _template, entry.Messageid, entry.Status, entry.Statustext
    //                );

    //                return; // موفق
    //            }
    //            catch (ApiException ex)
    //            {
    //                // این‌ها خطاهای سمت سرویس هستند (مثل 424/426/431/418) 10
    //                _logger.LogError(ex, "Kavenegar ApiException. receptor={Receptor}, template={Template}, token={Token}",
    //                    receptor, _template, token);

    //                // ApiException را retry نکن (معمولاً منطقی نیست)
    //                throw new Exception("خطا از سمت کاوه‌نگار: " + ex.Message, ex);
    //            }
    //            catch (HttpException ex)
    //            {
    //                _logger.LogWarning(ex, "Kavenegar HttpException (attempt {Attempt}/{Max}). receptor={Receptor}",
    //                    attempt + 1, maxRetry + 1, receptor);

    //                if (attempt >= maxRetry)
    //                    throw new Exception("خطای اتصال به کاوه‌نگار: " + ex.Message, ex);

    //                await Task.Delay(400 * (attempt + 1)); // backoff کوچک
    //            }
    //        }
    //    }

    //    private static string NormalizeIranMobile(string input)
    //    {
    //        var s = (input ?? "").Trim();
    //        s = ConvertFaDigitsToEn(s);
    //        s = Regex.Replace(s, @"\D", "");

    //        if (s.StartsWith("0098")) s = "0" + s[4..];
    //        else if (s.StartsWith("98")) s = "0" + s[2..];

    //        // خروجی 09xxxxxxxxx
    //        return s;
    //    }

    //    private static string NormalizeToken(string input)
    //    {
    //        var s = (input ?? "").Trim();
    //        s = ConvertFaDigitsToEn(s);

    //        // طبق مستندات: space/newline/underline ممنوع (431) 11
    //        s = s.Replace(" ", "")
    //             .Replace("\n", "")
    //             .Replace("\r", "")
    //             .Replace("_", "");

    //        return s;
    //    }

    //    private static string ConvertFaDigitsToEn(string s)
    //    {
    //        return s
    //            .Replace("۰", "0").Replace("۱", "1").Replace("۲", "2").Replace("۳", "3").Replace("۴", "4")
    //            .Replace("۵", "5").Replace("۶", "6").Replace("۷", "7").Replace("۸", "8").Replace("۹", "9");
    //    }
    //}

}
