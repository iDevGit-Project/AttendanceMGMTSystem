using Attendance.Data.Identity;
using Attendance.Data.VModels.Accounts;
using Attendance.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace Attendance.Web.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<AppUser> _signInManager;
        private readonly UserManager<AppUser> _userManager;
        private readonly ISmsSender _sms;

        public AccountController(SignInManager<AppUser> signInManager, UserManager<AppUser> userManager, ISmsSender sms)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _sms = sms;
        }

        // --- Helpers ---
        private static string NormalizePhone(string input)
        {
            if (string.IsNullOrWhiteSpace(input)) return "";

            // fa -> en digits
            input = input.Replace("۰", "0").Replace("۱", "1").Replace("۲", "2").Replace("۳", "3").Replace("۴", "4")
                         .Replace("۵", "5").Replace("۶", "6").Replace("۷", "7").Replace("۸", "8").Replace("۹", "9");

            input = Regex.Replace(input, @"\s+", "");
            input = Regex.Replace(input, @"[^\d\+]", "");

            // Normalize Iranian format to 09xxxxxxxxx
            // +98912... => 0912...
            if (input.StartsWith("+98")) input = "0" + input.Substring(3);
            // 98 912... => 0912...
            if (input.StartsWith("98") && input.Length >= 12) input = "0" + input.Substring(2);
            // 912... => 0912...
            if (input.Length == 10 && input.StartsWith("9")) input = "0" + input;

            return input;
        }

        private async Task<bool> IsPrivilegedAsync(AppUser user)
        {
            return await _userManager.IsInRoleAsync(user, "Developer")
                || await _userManager.IsInRoleAsync(user, "Admin");
        }

        // -------- OTP: Step 1 (Request) --------
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Otp(string? returnUrl = null)
        {
            return View(new OtpRequestViewModel { ReturnUrl = returnUrl });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Otp(OtpRequestViewModel model, string? returnUrl = null)
        {
            model.ReturnUrl = returnUrl;

            if (!ModelState.IsValid) return View(model);

            const string genericMsg = "اگر اطلاعات درست باشد، کد تایید ارسال می‌شود.";

            var phone = NormalizePhone(model.PhoneNumber);

            // اگر فرمت اشتباه بود، باز هم پیام عمومی بده (برای جلوگیری از حدس)
            // اما چون UX مهم است، اینجا می‌توانیم خطای فرم هم بدهیم. اگر ترجیح می‌دهی کاملاً عمومی باشد، بگو.
            if (!Regex.IsMatch(phone, @"^09\d{9}$"))
            {
                ModelState.AddModelError(nameof(model.PhoneNumber), "شماره موبایل معتبر نیست. مثال: 09123456789");
                return View(model);
            }

            // ✅ جستجو بر اساس PhoneNumber
            var user = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == phone);

            // جلوگیری از user enumeration
            if (user == null)
            {
                TempData["SuccessMessage"] = genericMsg;
                return RedirectToAction(nameof(OtpVerify), new { phoneNumber = phone, returnUrl, rememberMe = model.RememberMe });
            }

            // فقط Admin/Developer
            if (!await IsPrivilegedAsync(user))
            {
                TempData["SuccessMessage"] = genericMsg;
                return RedirectToAction(nameof(OtpVerify), new { phoneNumber = phone, returnUrl, rememberMe = model.RememberMe });
            }

            // Optional: اگر می‌خوای فقط شماره تایید شده اجازه OTP داشته باشد
            // (پیشنهاد امنیتی: در prod فعالش کن)
            // if (!user.PhoneNumberConfirmed)
            // {
            //     TempData["SuccessMessage"] = genericMsg;
            //     return RedirectToAction(nameof(OtpVerify), new { phoneNumber = phone, returnUrl, rememberMe = model.RememberMe });
            // }

            // ✅ تولید OTP
            var code = await _userManager.GenerateTwoFactorTokenAsync(user, TokenOptions.DefaultPhoneProvider);

            // ✅ ارسال پیامک
            await _sms.SendAsync(phone, $"کد ورود شما: {code}");

            TempData["SuccessMessage"] = genericMsg;
            return RedirectToAction(nameof(OtpVerify), new { phoneNumber = phone, returnUrl, rememberMe = model.RememberMe });
        }

        // -------- OTP: Step 2 (Verify) --------
        [HttpGet]
        [AllowAnonymous]
        public IActionResult OtpVerify(string phoneNumber, string? returnUrl = null, bool rememberMe = false)
        {
            return View(new OtpVerifyViewModel
            {
                PhoneNumber = NormalizePhone(phoneNumber),
                ReturnUrl = returnUrl,
                RememberMe = rememberMe
            });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> OtpVerify(OtpVerifyViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var phone = NormalizePhone(model.PhoneNumber);
            var user = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == phone);

            // پیام کلی
            if (user == null || !await IsPrivilegedAsync(user))
            {
                ModelState.AddModelError("", "کد تایید نامعتبر است.");
                return View(model);
            }

            var isValid = await _userManager.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultPhoneProvider, model.Code);

            if (!isValid)
            {
                ModelState.AddModelError("", "کد تایید نامعتبر است.");
                return View(model);
            }

            await _signInManager.SignInAsync(user, isPersistent: model.RememberMe);

            if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                return Redirect(model.ReturnUrl);

            return RedirectToAction("Index", "Home");
        }

        // ---------------- Login ----------------
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            return View(new LoginViewModel());
        }

        [HttpPost]
        [AllowAnonymous] // ✅ خیلی مهم اگر FallbackPolicy/Authorize دارید
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            // ✅ فقط لوکال قبول کن
            returnUrl = (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                ? returnUrl
                : Url.Content("~/");

            if (!ModelState.IsValid)
            {
                TempData["NotifyType"] = "error";
                TempData["NotifyMessage"] = "فرم معتبر نیست. لطفاً ورودی‌ها را بررسی کنید.";
                ViewBag.ReturnUrl = returnUrl;
                return View(model);
            }

            // اگر کاربر قبلاً لاگین بوده، خروج
            await _signInManager.SignOutAsync();

            var result = await _signInManager.PasswordSignInAsync(
                model.Username,
                model.Password,
                model.RememberMe,
                lockoutOnFailure: true);

            if (result.Succeeded)
            {
                TempData["NotifyType"] = "success";
                TempData["NotifyMessage"] = "ورود با موفقیت انجام شد.";
                // ✅ Redirect سمت سرور (نه JS)
                return Redirect(returnUrl);
            }

            if (result.RequiresTwoFactor)
            {
                // اگر روزی 2FA داخلی Identity را فعال کردی
                TempData["NotifyType"] = "info";
                TempData["NotifyMessage"] = "این حساب نیاز به تایید دومرحله‌ای دارد. لطفاً از ورود پیامکی استفاده کنید.";
                return RedirectToAction(nameof(Otp), new { returnUrl });
            }

            if (result.IsLockedOut)
            {
                TempData["NotifyType"] = "error";
                TempData["NotifyMessage"] = "حساب شما موقتاً قفل شده است. کمی بعد دوباره تلاش کنید.";
                ViewBag.ReturnUrl = returnUrl;
                return View(model);
            }

            TempData["NotifyType"] = "error";
            TempData["NotifyMessage"] = "نام کاربری یا رمز عبور اشتباه است.";
            ViewBag.ReturnUrl = returnUrl;
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            Response.Cookies.Delete(".AspNetCore.Identity.Application");
            return RedirectToAction(nameof(Login));
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult AccessDenied() => View();
    }
}
