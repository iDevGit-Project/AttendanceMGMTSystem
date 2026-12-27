using Attendance.Data.Conext;
using Attendance.Data.Identity;
using Attendance.Data.VModels.Accounts;
using Attendance.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using System.Text.RegularExpressions;

namespace Attendance.Web.Controllers
{
    public class AccountController : Controller
    {
        private readonly SignInManager<AppUser> _signInManager;
        private readonly UserManager<AppUser> _userManager;
        private readonly ApplicationDbContext _db;
        private readonly ISmsSender _sms;

        public AccountController(SignInManager<AppUser> signInManager, UserManager<AppUser> userManager, ISmsSender sms, ApplicationDbContext db)
        {
            _signInManager = signInManager;
            _userManager = userManager;
            _sms = sms;
            _db = db;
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

        // =========================
        // AJAX: Request OTP by Phone
        // URL: POST /Account/OtpRequestAjax
        // =========================
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> OtpRequestAjax([FromForm] string phoneNumber, [FromForm] string? returnUrl = null)
        {
            // پیام عمومی ضد user-enumeration (همیشه همین پیام را به کاربر بده)
            const string publicMessage = "اگر شماره صحیح باشد، کد تایید ارسال می‌شود.";

            try
            {
                // 1) نرمال‌سازی شماره
                var phone = NormalizeIranMobile(phoneNumber);

                // اگر کاربر شماره خالی/نامعتبر زد، باز هم پیام عمومی بده (نذار بفهمه چی غلطه)
                if (string.IsNullOrWhiteSpace(phone) || phone.Length < 10)
                    return Ok(new { ok = true, message = publicMessage });

                // 2) Rate Limit ساده (پیشنهادی)
                // هر شماره هر 60 ثانیه فقط یک درخواست
                // (برای کامل شدن این بخش باید IMemoryCache در DI داشته باشی: builder.Services.AddMemoryCache();)
                var cache = HttpContext.RequestServices.GetService<Microsoft.Extensions.Caching.Memory.IMemoryCache>();
                if (cache != null)
                {
                    var key = $"otp:req:{phone}";
                    if (cache.TryGetValue(key, out _))
                        return Ok(new { ok = true, message = publicMessage });

                    cache.Set(key, true, TimeSpan.FromSeconds(60));
                }

                // 3) پیدا کردن کاربر با همین شماره
                // نکته مهم: PhoneNumber را در DB نرمال ذخیره کن (همان NormalizeIranMobile)
                var user = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == phone);

                // nextUrl را حتی در حالت عمومی هم برگردانیم
                // (تا کاربر بعد از ارسال پیامک وارد صفحه تایید شود)
                var safeReturnUrl = (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl)) ? returnUrl : Url.Content("~/");
                var nextUrl = Url.Action("OtpVerify", "Account", new { phoneNumber = phone, returnUrl = safeReturnUrl });

                // 4) اگر کاربر نبود => پیام عمومی
                if (user == null)
                    return Ok(new { ok = true, message = publicMessage, nextUrl });

                // 5) فقط Developer/Admin مجازند
                var isDev = await _userManager.IsInRoleAsync(user, "Developer");
                var isAdmin = await _userManager.IsInRoleAsync(user, "Admin");
                if (!isDev && !isAdmin)
                    return Ok(new { ok = true, message = publicMessage, nextUrl });

                // 6) تولید OTP (TwoFactorToken)
                // اگر می‌خواهی خطاهای عجیب نگیری، بهتر است این را همیشه داشته باشی:
                // builder.Services.AddIdentity<AppUser, IdentityRole>().AddDefaultTokenProviders();
                var code = await _userManager.GenerateTwoFactorTokenAsync(user, TokenOptions.DefaultPhoneProvider);

                // 7) ارسال SMS (در سرویس شما token می‌فرستیم)
                await _sms.SendAsync(phone, code);

                // 8) خروجی موفق
                // نکته: برای جلوگیری از user-enumeration می‌توانی message را همان publicMessage نگه داری.
                // ولی چون خودت می‌خواهی UI مرحله‌ای و شفاف باشد، "کد ارسال شد" را برمی‌گردانیم.
                return Ok(new
                {
                    ok = true,
                    message = "کد تایید ارسال شد.",
                    nextUrl
                });
            }
            catch (Exception ex)
            {
                // برای SWAL
                // در Production بهتره detail را ندهی (امنیتی). می‌تونی فقط در Development برگردانی.
                var isDevEnv = HttpContext.RequestServices.GetService<IWebHostEnvironment>()?.IsDevelopment() == true;

                return StatusCode(500, new
                {
                    ok = false,
                    message = "خطای سرور",
                    detail = isDevEnv ? ex.Message : null
                });
            }
        }


        // =========================
        // AJAX: Verify OTP by Phone
        // URL: POST /Account/OtpVerifyAjax
        // =========================
        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> OtpVerifyAjax([FromForm] string phoneNumber, [FromForm] string code, [FromForm] bool rememberMe, [FromForm] string? returnUrl)
        {
            try
            {
                var phone = NormalizeIranMobile(phoneNumber);
                var cleanCode = NormalizeOtpCode(code);

                var user = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == phone);

                // پیام عمومی
                if (user == null)
                    return Ok(new { ok = false, message = "کد تایید نامعتبر است." });

                var allowed =
                    await _userManager.IsInRoleAsync(user, "Developer") ||
                    await _userManager.IsInRoleAsync(user, "Admin");

                if (!allowed)
                    return Ok(new { ok = false, message = "کد تایید نامعتبر است." });

                var valid = await _userManager.VerifyTwoFactorTokenAsync(user, TokenOptions.DefaultPhoneProvider, cleanCode);

                if (!valid)
                    return Ok(new { ok = false, message = "کد تایید نامعتبر است." });

                await _signInManager.SignInAsync(user, isPersistent: rememberMe);

                // =====================================================
                // NEW: Register Session For OTP AJAX Login
                // =====================================================

                await LogLoginAttemptAsync(
                    user,
                    "OTP",
                    "Success"
                );

                var sessionId = await CreateSessionAsync(
                    user,
                    isOtp: true
                );

                HttpContext.Session.SetString(
                    "CurrentSessionId",
                    sessionId.ToString()
                );

                var redirect = (!string.IsNullOrWhiteSpace(returnUrl) && Url.IsLocalUrl(returnUrl))
                    ? returnUrl
                    : Url.Content("~/");

                return Ok(new { ok = true, message = "ورود با موفقیت انجام شد.", redirect });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { ok = false, message = "خطای سرور", detail = ex.Message });
            }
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

        // =========================
        // OTP by PHONE: Step 1 (Request)
        // =========================
        [HttpGet]
        [AllowAnonymous]
        public IActionResult OtpByPhone(string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;
            return View(new OtpRequestByPhoneViewModel());
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> OtpByPhone(OtpRequestByPhoneViewModel model, string? returnUrl = null)
        {
            ViewBag.ReturnUrl = returnUrl;

            if (!ModelState.IsValid)
            {
                TempData["NotifyType"] = "error";
                TempData["NotifyMessage"] = "شماره موبایل معتبر نیست.";
                TempData["NotifyRedirect"] = "";
                return View(model);
            }

            var phone = NormalizeIranMobile(model.PhoneNumber);

            // پیدا کردن کاربر با موبایل (بدون لو دادن نتیجه)
            var user = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == phone);

            // پیام عمومی ضد Enumeration
            TempData["NotifyType"] = "success";
            TempData["NotifyMessage"] = "اگر شماره صحیح باشد، کد تایید ارسال می‌شود.";
            TempData["NotifyRedirect"] = "";

            // همیشه به مرحله Verify برو (حتی اگر user=null) تا اطلاعات لو نره
            if (user == null)
            {
                return RedirectToAction(nameof(OtpVerifyByPhone), new { phoneNumber = phone, returnUrl });
            }

            // فقط Developer/Admin مجازند
            var isAllowed =
                await _userManager.IsInRoleAsync(user, "Developer") ||
                await _userManager.IsInRoleAsync(user, "Admin");

            if (!isAllowed)
            {
                // باز هم پیام عمومی
                return RedirectToAction(nameof(OtpVerifyByPhone), new { phoneNumber = phone, returnUrl });
            }

            // اگر شماره تایید نشده، (اختیاری) می‌تونی اجازه ندی؛
            // ولی چون OTP هدفش تایید شماره است، ما اجازه میدیم ارسال انجام شود.
            // اگر خواستی سخت‌گیرانه کنی: if(!user.PhoneNumberConfirmed) ...

            // تولید توکن OTP با Provider تلفن
            var code = await _userManager.GenerateTwoFactorTokenAsync(user, TokenOptions.DefaultPhoneProvider);

            // ارسال پیامک: در Lookup فقط token می‌فرستی (سرویس شما messageOrToken می‌گیره)
            await _sms.SendAsync(phone, code);

            // به صفحه ورود کد هدایت کن
            return RedirectToAction(nameof(OtpVerifyByPhone), new { phoneNumber = phone, returnUrl });
        }

        // =========================
        // OTP by PHONE: Step 2 (Verify)
        // =========================
        [HttpGet]
        [AllowAnonymous]
        public IActionResult OtpVerifyByPhone(string phoneNumber, string? returnUrl = null)
        {
            return View(new OtpVerifyByPhoneViewModel
            {
                PhoneNumber = NormalizeIranMobile(phoneNumber),
                ReturnUrl = returnUrl
            });
        }

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> OtpVerifyByPhone(OtpVerifyByPhoneViewModel model)
        {
            model.PhoneNumber = NormalizeIranMobile(model.PhoneNumber);

            if (!ModelState.IsValid)
                return View(model);

            var user = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == model.PhoneNumber);

            // پیام عمومی
            if (user == null)
            {
                ModelState.AddModelError("", "کد تایید نامعتبر است.");
                return View(model);
            }

            // فقط Developer/Admin مجازند
            var isAllowed =
                await _userManager.IsInRoleAsync(user, "Developer") ||
                await _userManager.IsInRoleAsync(user, "Admin");

            if (!isAllowed)
            {
                ModelState.AddModelError("", "کد تایید نامعتبر است.");
                return View(model);
            }

            var code = NormalizeOtpCode(model.Code);

            var isValid = await _userManager.VerifyTwoFactorTokenAsync(
                user, TokenOptions.DefaultPhoneProvider, code);

            if (!isValid)
            {
                ModelState.AddModelError("", "کد تایید نامعتبر است.");
                return View(model);
            }

            // ورود نهایی
            await _signInManager.SignInAsync(user, isPersistent: model.RememberMe);

            // =====================================================
            // NEW: Register Session For OTP Login
            // =====================================================

            await LogLoginAttemptAsync(
                user,
                "OTP",
                "Success"
            );

            var sessionId = await CreateSessionAsync(
                user,
                isOtp: true
            );

            HttpContext.Session.SetString(
                "CurrentSessionId",
                sessionId.ToString()
            );

            // پیام موفق + ریدایرکت امن
            var safeReturn = (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
                ? model.ReturnUrl
                : Url.Content("~/");

            TempData["NotifyType"] = "success";
            TempData["NotifyMessage"] = "ورود با موفقیت انجام شد. در حال انتقال...";
            TempData["NotifyRedirect"] = safeReturn;

            // اینجا View را برگردان تا SWAL اجرا شود (مثل Login)
            return View(model);
        }

        // =========================
        // Helpers
        // =========================
        private static string NormalizeIranMobile(string input)
        {
            var s = (input ?? "").Trim();
            s = ConvertFaDigitsToEn(s);
            s = Regex.Replace(s, @"\D", "");

            if (s.StartsWith("0098")) s = "0" + s.Substring(4);
            else if (s.StartsWith("98")) s = "0" + s.Substring(2);

            return s;
        }

        private static string NormalizeOtpCode(string input)
        {
            var s = (input ?? "").Trim();
            s = ConvertFaDigitsToEn(s);
            s = Regex.Replace(s, @"\D", ""); // فقط رقم
            return s;
        }

        private static string ConvertFaDigitsToEn(string s)
        {
            return (s ?? "")
                .Replace("۰", "0").Replace("۱", "1").Replace("۲", "2").Replace("۳", "3").Replace("۴", "4")
                .Replace("۵", "5").Replace("۶", "6").Replace("۷", "7").Replace("۸", "8").Replace("۹", "9");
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
            TempData["NotifyMessage"] = "ورود با موفقیت انجام شد.";

            await LogLoginAttemptAsync(user, "OTP", "Success");
            var sessionId = await CreateSessionAsync(user, isOtp: true);
            HttpContext.Session.SetString("CurrentSessionId", sessionId.ToString());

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


        // =========================================================
        // POST - LOGIN
        // Standard + AJAX Authentication
        // =========================================================

        [HttpPost]
        [AllowAnonymous]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model,string? returnUrl = null)
        {
            returnUrl ??= Url.Content("~/");

            // -----------------------------------------------------
            // 1. Detect AJAX Request
            // -----------------------------------------------------

            var isAjax = string.Equals(
                Request.Headers["X-Requested-With"],
                "XMLHttpRequest",
                StringComparison.OrdinalIgnoreCase
            );

            // -----------------------------------------------------
            // 2. Normalize Input
            // -----------------------------------------------------

            model.Username = (model.Username ?? "").Trim();
            model.Password = (model.Password ?? "").Trim();

            // -----------------------------------------------------
            // 3. Helper: Login Failure
            // -----------------------------------------------------

            IActionResult LoginFailed(
                string message,
                int statusCode = 400,
                int? remainingAttempts = null)
            {
                if (isAjax)
                {
                    return StatusCode(statusCode, new
                    {
                        success = false,
                        message,
                        remainingAttempts
                    });
                }

                TempData["NotifyType"] = "error";
                TempData["NotifyMessage"] = message;
                TempData["NotifyRedirect"] = "";

                if (remainingAttempts.HasValue)
                {
                    TempData["RemainingAttempts"] =
                        remainingAttempts.Value;
                }
                else
                {
                    TempData.Remove("RemainingAttempts");
                }

                return View(model);
            }

            // -----------------------------------------------------
            // 4. Model Validation
            // -----------------------------------------------------

            if (!ModelState.IsValid)
            {
                return LoginFailed(
                    "اطلاعات فرم ورود معتبر نیست. لطفاً نام کاربری و رمز عبور را بررسی کنید."
                );
            }

            const string invalidMsg =
                "نام کاربری یا رمز عبور اشتباه است.";

            // -----------------------------------------------------
            // 5. Find User
            // -----------------------------------------------------

            var user = await _userManager.FindByNameAsync(
                model.Username
            );

            if (user == null)
            {
                return LoginFailed(
                    invalidMsg,
                    StatusCodes.Status401Unauthorized
                );
            }

            // -----------------------------------------------------
            // 6. Check Developer Role
            // -----------------------------------------------------

            var isDeveloper =
                await _userManager.IsInRoleAsync(
                    user,
                    "Developer"
                );

            // -----------------------------------------------------
            // 7. Real Password Validation
            // -----------------------------------------------------

            var check =
                await _signInManager.CheckPasswordSignInAsync(
                    user,
                    model.Password,
                    lockoutOnFailure: !isDeveloper
                );

            // =====================================================
            // 8. SUCCESS
            // =====================================================

            if (check.Succeeded)
            {
                // Identity Authentication Cookie
                await _signInManager.SignInAsync(
                    user,
                    isPersistent: model.RememberMe
                );

                // Reset Failed Attempts
                await _userManager.ResetAccessFailedCountAsync(
                    user
                );

                TempData.Remove("RemainingAttempts");

                // -------------------------------------------------
                // Security Logging
                // -------------------------------------------------

                await LogLoginAttemptAsync(
                    user,
                    "Password",
                    "Success"
                );

                // -------------------------------------------------
                // Create User Session
                // -------------------------------------------------

                var sessionId = await CreateSessionAsync(
                    user,
                    isOtp: false
                );

                HttpContext.Session.SetString(
                    "CurrentSessionId",
                    sessionId.ToString()
                );

                // -------------------------------------------------
                // Safe Redirect
                // -------------------------------------------------

                var redirectUrl =
                    !string.IsNullOrWhiteSpace(returnUrl) &&
                    Url.IsLocalUrl(returnUrl)
                        ? returnUrl
                        : Url.Action("Index", "Home") ?? "/Home/Index";

                // -------------------------------------------------
                // AJAX Success
                // -------------------------------------------------

                if (isAjax)
                {
                    TempData.Remove("NotifyType");
                    TempData.Remove("NotifyMessage");
                    TempData.Remove("NotifyRedirect");

                    return Ok(new
                    {
                        success = true,
                        message = "ورود شما با موفقیت انجام شد.",
                        redirectUrl
                    });
                }

                // -------------------------------------------------
                // Standard Login Success
                // -------------------------------------------------

                TempData["NotifyType"] = "success";
                TempData["NotifyMessage"] =
                    "با موفقیت وارد شدید.";
                TempData["NotifyRedirect"] = "";

                return LocalRedirect(redirectUrl);
            }

            // =====================================================
            // 9. LOCKED ACCOUNT
            // =====================================================

            if (check.IsLockedOut)
            {
                await LogLoginAttemptAsync(
                    user,
                    "Password",
                    "Locked",
                    remainingAttempts: 0
                );

                return LoginFailed(
                    "حساب شما به مدت ۱۰ دقیقه قفل شد.",
                    StatusCodes.Status423Locked,
                    remainingAttempts: 0
                );
            }

            // =====================================================
            // 10. NOT ALLOWED
            // =====================================================

            if (check.IsNotAllowed)
            {
                await LogLoginAttemptAsync(
                    user,
                    "Password",
                    "NotAllowed"
                );

                return LoginFailed(
                    "اجازه ورود برای این حساب صادر نشده است.",
                    StatusCodes.Status403Forbidden
                );
            }

            // =====================================================
            // 11. FAILED PASSWORD
            // =====================================================

            if (!isDeveloper)
            {
                var failed =
                    await _userManager.GetAccessFailedCountAsync(
                        user
                    );

                var max = 5;

                var remaining = Math.Max(
                    0,
                    max - failed
                );

                await LogLoginAttemptAsync(
                    user,
                    "Password",
                    "Failed",
                    remainingAttempts: remaining
                );

                return LoginFailed(
                    $"اطلاعات ورود اشتباه است. {remaining} تلاش باقی مانده.",
                    StatusCodes.Status401Unauthorized,
                    remaining
                );
            }

            // -----------------------------------------------------
            // Developer Failed Login
            // -----------------------------------------------------

            await LogLoginAttemptAsync(
                user,
                "Password",
                "Failed"
            );

            return LoginFailed(
                invalidMsg,
                StatusCodes.Status401Unauthorized
            );
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            try
            {
                // 1) گرفتن SessionId ذخیره شده (که long است)
                var sessionIdStr = HttpContext.Session.GetString("CurrentSessionId");

                if (!string.IsNullOrWhiteSpace(sessionIdStr) && long.TryParse(sessionIdStr, out var sessionId))
                {
                    // 2) سشن را از دیتابیس پیدا کن
                    var session = await _db.UserSessions.FirstOrDefaultAsync(x => x.Id == sessionId);

                    // 3) اگر پیدا شد و هنوز خروج ثبت نشده بود، خروج را ثبت کن
                    if (session != null && session.LogoutAtUtc == null)
                    {
                        session.LogoutAtUtc = DateTime.UtcNow;

                        // اگر تابع تولید تاریخ شمسی داری همینجا استفاده کن.
                        // در غیر این صورت همین خط زیر کافی است:
                        session.LogoutAtShamsi = DateTime.Now.ToString("yyyy/MM/dd HH:mm:ss");

                        await _db.SaveChangesAsync();
                    }
                }

                // 4) پاک کردن CurrentSessionId از Session
                HttpContext.Session.Remove("CurrentSessionId");

                // 5) خروج از Identity
                await _signInManager.SignOutAsync();

                // 6) حذف کوکی Identity (اختیاری ولی خوب)
                Response.Cookies.Delete(".AspNetCore.Identity.Application");

                return RedirectToAction(nameof(Login));
            }
            catch
            {
                // در بدترین حالت هم کاربر را خارج کن
                HttpContext.Session.Remove("CurrentSessionId");
                await _signInManager.SignOutAsync();
                Response.Cookies.Delete(".AspNetCore.Identity.Application");
                return RedirectToAction(nameof(Login));
            }
        }

        [HttpGet]
        [AllowAnonymous]
        public IActionResult AccessDenied() => View();

        private async Task LogLoginAttemptAsync(AppUser? user, string type, string result, int? remainingAttempts = null, bool suspected = false, string? reason = null)
        {
            var ip = Attendance.Web.Services.SecurityAudit.SecurityAuditHelpers.GetClientIp(HttpContext);
            var ua = Request.Headers.UserAgent.ToString();
            var (os, browser) = Attendance.Web.Services.SecurityAudit.SecurityAuditHelpers.ParseUaBasic(ua);

            var attempt = new Attendance.Data.Security.LoginAttempt
            {
                UserId = user?.Id,
                UserName = user?.UserName,
                Type = type,
                Result = result,
                Ip = ip,
                UserAgent = ua,
                Os = os,
                Browser = browser,
                AtUtc = DateTime.UtcNow,
                AtShamsi = Attendance.Web.Services.SecurityAudit.SecurityAuditHelpers.ToShamsi(DateTime.UtcNow),
                RemainingAttempts = remainingAttempts,
                IsNetworkSuspected = suspected,
                NetworkSuspectReason = reason
            };

            // چون AccountController DB را مستقیم ندارد، ساده‌ترین حالت:
            // از DI یک ApplicationDbContext تزریق کن (بدون تغییر ساختار)
            _db.LoginAttempts.Add(attempt);
            await _db.SaveChangesAsync();
        }

        // =========================================================
        // CREATE USER SESSION
        // ثبت نشست کاربر هنگام ورود موفق
        // =========================================================

        private async Task<long> CreateSessionAsync(AppUser user, bool isOtp, bool suspected = false, string? reason = null)
        {
            // -----------------------------------------
            // 1. Client Information
            // -----------------------------------------

            var ip =
                Attendance.Web.Services.SecurityAudit.SecurityAuditHelpers
                    .GetClientIp(HttpContext);

            var ua = Request.Headers.UserAgent.ToString();

            var (os, browser) =
                Attendance.Web.Services.SecurityAudit.SecurityAuditHelpers
                    .ParseUaBasic(ua);

            // -----------------------------------------
            // 2. User Role
            // -----------------------------------------

            var role =
                await _userManager.IsInRoleAsync(user, "Developer") ? "Developer" :
                await _userManager.IsInRoleAsync(user, "Admin") ? "Admin" :
                "User";

            // -----------------------------------------
            // 3. Current UTC Time
            // -----------------------------------------

            var nowUtc = DateTime.UtcNow;

            // -----------------------------------------
            // 4. Create User Session
            // -----------------------------------------


            var session = new Attendance.Data.Security.UserSession
            {
                UserId = user.Id,

                UserName = user.UserName ?? "",

                RoleAtLogin = role,

                Ip = ip,

                UserAgent = ua,

                Os = os,

                Browser = browser,

                LoginAtUtc = nowUtc,

                LoginAtShamsi =Attendance.Web.Services.SecurityAudit.SecurityAuditHelpers.ToShamsi(nowUtc),

                IsSuccessLogin = true,

                IsOtpLogin = isOtp,

                IsNetworkSuspected = suspected,

                NetworkSuspectReason = reason,

                // =====================================
                // NEW: Session Timeout Management
                // =====================================

                // زمان اولیه آخرین فعالیت
                LastActivityAtUtc = nowUtc,

                // هنگام ورود موفق هنوز خروجی اتفاق نیفتاده است
                LogoutReason = null
            };

            // -----------------------------------------
            // 5. Save Session
            // -----------------------------------------

            var userId = await _userManager.GetUserIdAsync(user);

            if (string.IsNullOrWhiteSpace(userId))
            {
                throw new InvalidOperationException(
                    "Cannot create a user session without a valid UserId.");
            }

            session.UserId = userId;
            session.ClientType = "Web";

            var entry = _db.UserSessions.Add(session);

            // Ensure the tracked entity contains the correct UserId.
            entry.Property(x => x.UserId).CurrentValue = userId;

            // Validate the tracked value before database persistence.
            if (!string.Equals(
                    entry.Property(x => x.UserId).CurrentValue,
                    userId,
                    StringComparison.Ordinal))
            {
                throw new InvalidOperationException(
                    "UserSession UserId tracking validation failed.");
            }

            await _db.SaveChangesAsync();

            //_db.UserSessions.Add(session);

            await _db.SaveChangesAsync();

            // -----------------------------------------
            // 6. Return Session ID
            // -----------------------------------------

            return session.Id;
        }

        // =========================================================
        // POST - Renew User Session
        // تمدید نشست کاربر پس از تأیید فعالیت
        // =========================================================

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RenewSession()
        {
            var configuration =
                HttpContext.RequestServices.GetRequiredService<IConfiguration>();

            var idleTimeoutMinutes =
                configuration.GetValue<int?>(
                    "SessionTimeout:IdleMinutes") ?? 120;

            if (idleTimeoutMinutes < 1)
            {
                idleTimeoutMinutes = 120;
            }

            // -----------------------------------------
            // 1. Validate Authentication
            // -----------------------------------------

            if (User?.Identity?.IsAuthenticated != true)
            {
                return Unauthorized(new
                {
                    success = false,
                    expired = true,
                    message = "نشست کاربری معتبر نیست. لطفاً دوباره وارد شوید."
                });
            }

            // -----------------------------------------
            // 2. Read Current Session ID
            // -----------------------------------------

            var sessionIdValue =
                HttpContext.Session.GetString("CurrentSessionId");

            if (string.IsNullOrWhiteSpace(sessionIdValue) ||
                !long.TryParse(sessionIdValue, out var sessionId) ||
                sessionId <= 0)
            {
                return Unauthorized(new
                {
                    success = false,
                    expired = true,
                    message = "شناسه نشست کاربری معتبر نیست."
                });
            }

            // -----------------------------------------
            // 3. Get Current Identity User ID
            // -----------------------------------------

            var userId = _userManager.GetUserId(User);

            if (string.IsNullOrWhiteSpace(userId))
            {
                return Unauthorized(new
                {
                    success = false,
                    expired = true,
                    message = "هویت کاربر قابل شناسایی نیست."
                });
            }

            // -----------------------------------------
            // 4. Retrieve Session From Database
            // -----------------------------------------

            var session = await _db.UserSessions
                .FirstOrDefaultAsync(x =>
                    x.Id == sessionId &&
                    x.UserId == userId);

            if (session == null)
            {
                return Unauthorized(new
                {
                    success = false,
                    expired = true,
                    message = "نشست کاربری در سیستم یافت نشد."
                });
            }

            // -----------------------------------------
            // 5. Check Closed Session
            // -----------------------------------------

            if (session.LogoutAtUtc.HasValue)
            {
                return Unauthorized(new
                {
                    success = false,
                    expired = true,
                    message = "این نشست قبلاً پایان یافته است."
                });
            }

            // -----------------------------------------
            // 6. Calculate Idle Timeout
            // -----------------------------------------

            var nowUtc = DateTime.UtcNow;

            var lastActivityUtc =
                session.LastActivityAtUtc ?? session.LoginAtUtc;

            var idleDuration = nowUtc - lastActivityUtc;

            // -----------------------------------------
            // 7. Reject Expired Session
            // -----------------------------------------

            if (idleDuration >= TimeSpan.FromMinutes(idleTimeoutMinutes))
            {
                session.LogoutAtUtc = nowUtc;

                session.LogoutReason = "IdleTimeout";

                session.LogoutAtShamsi =
                    Attendance.Web.Services.SecurityAudit
                        .SecurityAuditHelpers.ToShamsi(nowUtc);

                await _db.SaveChangesAsync();

                // حذف شناسه نشست جاری
                HttpContext.Session.Remove("CurrentSessionId");

                // خروج از Identity
                await _signInManager.SignOutAsync();

                return Unauthorized(new
                {
                    success = false,
                    expired = true,
                    message = "مدت مجاز عدم فعالیت به پایان رسیده است. لطفاً مجدداً وارد شوید."
                });
            }

            // -----------------------------------------
            // 8. Renew Session
            // -----------------------------------------

            session.LastActivityAtUtc = nowUtc;

            await _db.SaveChangesAsync();

            // -----------------------------------------
            // 9. Return Success Response
            // -----------------------------------------

            return Ok(new
            {
                success = true,

                expired = false,

                message = "نشست کاربری با موفقیت تمدید شد.",

                sessionId = session.Id,

                lastActivityAtUtc = session.LastActivityAtUtc,

                idleTimeoutMinutes = idleTimeoutMinutes,

                remainingSeconds = idleTimeoutMinutes * 60
            });
        }

        // =========================================================
        // GET - Session Timeout Status
        // بررسی وضعیت نشست بدون تمدید زمان فعالیت
        // =========================================================

        [HttpGet]
        [Authorize]
        public async Task<IActionResult> SessionTimeoutStatus()
        {
            var userId = _userManager.GetUserId(User);

            var sessionIdValue =
                HttpContext.Session.GetString("CurrentSessionId");

            if (string.IsNullOrWhiteSpace(userId) ||
                !long.TryParse(sessionIdValue, out var sessionId) ||
                sessionId <= 0)
            {
                return Unauthorized(new
                {
                    success = false,
                    expired = true,
                    message = "نشست کاربری معتبر نیست."
                });
            }

            var session = await _db.UserSessions
                .AsNoTracking()
                .FirstOrDefaultAsync(x =>
                    x.Id == sessionId &&
                    x.UserId == userId);

            if (session == null || session.LogoutAtUtc.HasValue)
            {
                return Unauthorized(new
                {
                    success = false,
                    expired = true,
                    message = "نشست کاربری پایان یافته است."
                });
            }

            var idleMinutes =
                HttpContext.RequestServices
                    .GetRequiredService<IConfiguration>()
                    .GetValue<int?>(
                    "SessionTimeout:IdleMinutes") ?? 120;

            var warningSeconds =
                 HttpContext.RequestServices
                    .GetRequiredService<IConfiguration>()
                    .GetValue<int?>(
                    "SessionTimeout:WarningSeconds") ?? 60;

            if (idleMinutes < 1)
                idleMinutes = 120;

            warningSeconds = Math.Clamp(
                warningSeconds,
                1,
                idleMinutes * 60
            );

            var nowUtc = DateTime.UtcNow;

            var lastActivityUtc =
                session.LastActivityAtUtc ?? session.LoginAtUtc;

            var expiresAtUtc =
                lastActivityUtc.AddMinutes(idleMinutes);

            var remainingSeconds = Math.Max(
                0,
                (int)Math.Ceiling(
                    (expiresAtUtc - nowUtc).TotalSeconds
                )
            );

            if (remainingSeconds == 0)
            {
                return Unauthorized(new
                {
                    success = false,
                    expired = true,
                    message = "مهلت نشست کاربری به پایان رسیده است."
                });
            }

            return Ok(new
            {
                success = true,
                expired = false,
                remainingSeconds,
                warningSeconds,
                idleMinutes
            });
        }
    }
}
