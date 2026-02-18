using Attendance.Data.Identity;
using Attendance.Data.Services;
using Attendance.Data.VModels.Accounts;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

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

        [HttpGet]
        [AllowAnonymous]
        public IActionResult Login(string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            return View(new LoginViewModel());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;

            if (!ModelState.IsValid) return View(model);

            var result = await _signInManager.PasswordSignInAsync(
                model.Username, model.Password, model.RememberMe, lockoutOnFailure: true);

            if (result.Succeeded)
            {
                if (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                    return Redirect(returnUrl);

                return RedirectToAction("Index", "Home");
            }

            if (result.IsLockedOut)
            {
                ModelState.AddModelError("", "حساب کاربری موقتاً قفل شده است. چند دقیقه دیگر تلاش کنید.");
                return View(model);
            }

            ModelState.AddModelError("", "نام کاربری یا رمز عبور اشتباه است.");
            return View(model);
        }

        // -------- OTP: Step 1 (Request) --------
        [HttpGet]
        [AllowAnonymous]
        public IActionResult Otp(string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            return View(new OtpRequestViewModel());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Otp(OtpRequestViewModel model, string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;

            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.FindByNameAsync(model.Username);
            // جلوگیری از user enumeration: پیام کلی و یکسان
            if (user == null || string.IsNullOrWhiteSpace(user.PhoneNumber))
            {
                TempData["ErrorMessage"] = "اگر اطلاعات درست باشد، کد تایید ارسال می‌شود.";
                return RedirectToAction(nameof(OtpVerify), new { username = model.Username, returnUrl });
            }

            // تولید کد OTP با Provider داخلی
            var code = await _userManager.GenerateTwoFactorTokenAsync(user, TokenOptions.DefaultPhoneProvider);

            // پیامک
            await _sms.SendAsync(user.PhoneNumber!, $"کد ورود شما: {code}");

            TempData["SuccessMessage"] = "کد تایید ارسال شد.";
            return RedirectToAction(nameof(OtpVerify), new { username = model.Username, returnUrl });
        }

        // -------- OTP: Step 2 (Verify) --------
        [HttpGet]
        [AllowAnonymous]
        public IActionResult OtpVerify(string username, string? returnUrl = null)
        {
            return View(new OtpVerifyViewModel { Username = username, ReturnUrl = returnUrl });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> OtpVerify(OtpVerifyViewModel model)
        {
            if (!ModelState.IsValid) return View(model);

            var user = await _userManager.FindByNameAsync(model.Username);
            // باز هم پیام عمومی
            if (user == null)
            {
                ModelState.AddModelError("", "کد تایید نامعتبر است.");
                return View(model);
            }

            var isValid = await _userManager.VerifyTwoFactorTokenAsync(
                user, TokenOptions.DefaultPhoneProvider, model.Code);

            if (!isValid)
            {
                ModelState.AddModelError("", "کد تایید نامعتبر است.");
                return View(model);
            }

            // ورود نهایی (بدون پسورد) بعد از تایید OTP
            await _signInManager.SignInAsync(user, isPersistent: model.RememberMe);

            if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                return Redirect(model.ReturnUrl);

            return RedirectToAction("Index", "Home");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Login", "Account");
        }

        [HttpGet]
        public IActionResult AccessDenied() => View();
    }

}
