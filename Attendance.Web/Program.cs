using Attendance.Data.Conext;
using Attendance.Data.Identity;
using Attendance.Web.Filters;
using Attendance.Web.Hubs;
using Attendance.Web.Middleware;
using Attendance.Web.Services;
using Attendance.Web.Services.Authentication;
using Attendance.Web.Services.DateTimes;
using Attendance.Web.Services.Reports;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using QuestPDF.Infrastructure;
using System.Globalization;

var builder = WebApplication.CreateBuilder(args);

// =============================================================
// QuestPDF Configuration
// Attendance-PDF v1.0
// =============================================================

QuestPDF.Settings.License = LicenseType.Community;

// =============================================================
// Attendance-SecureConfiguration v1.0
// SQL Server Configuration Validation
// =============================================================

// Configuration providers are registered by CreateBuilder.
// Development: User Secrets
// Production: Environment Variables / Secure Configuration Providers

var connectionString =
    builder.Configuration.GetConnectionString("DefaultConnection");

if (string.IsNullOrWhiteSpace(connectionString) ||
    connectionString.Contains("REPLACE_", StringComparison.Ordinal))
{
    throw new InvalidOperationException(
        "Configure ConnectionStrings:DefaultConnection before starting Attendance.Web.");
}

// اعتبارسنجی اتصال پیش‌فرض با SQL Provider اصلی پروژه
SqlConnectionStringBuilder sqlConnectionBuilder;

try
{
    sqlConnectionBuilder =
        new SqlConnectionStringBuilder(connectionString);
}
catch (ArgumentException)
{
    // جلوگیری از نمایش اطلاعات محرمانه اتصال
    throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection has an invalid SQL Server configuration.");
}

// بررسی مشخص بودن سرور و دیتابیس
if (string.IsNullOrWhiteSpace(sqlConnectionBuilder.DataSource) ||
    string.IsNullOrWhiteSpace(sqlConnectionBuilder.InitialCatalog))
{
    throw new InvalidOperationException(
        "ConnectionStrings:DefaultConnection must contain a valid Server and Database.");
}

// جلوگیری از فعال بودن MARS
// EF Core Transaction Savepoints - Warning 30004
if (sqlConnectionBuilder.MultipleActiveResultSets)
{
    throw new InvalidOperationException(
        "MultipleActiveResultSets must be disabled in ConnectionStrings:DefaultConnection.");
}

// ==============================
// DbContext
// ==============================

builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(connectionString));

// =====================================================
// Data Protection
// ذخیره دائمی و محافظت از کلیدها در Windows Server / IIS
// =====================================================

// مسیر ثابت خارج از پوشه Publish
var dataProtectionKeysPath = Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
    "AttendanceStudent",
    "DataProtection-Keys"
);

// در محیط توسعه، پوشه در صورت نیاز ساخته می‌شود.
// در Production پوشه باید از قبل توسط مدیر سرور ایجاد شده باشد.
//if (builder.Environment.IsDevelopment())
//{
//    Directory.CreateDirectory(dataProtectionKeysPath);
//}
//else if (!Directory.Exists(dataProtectionKeysPath))
//{
//    throw new DirectoryNotFoundException(
//        $"پوشه Data Protection یافت نشد: {dataProtectionKeysPath}. " +
//        "پیش از اجرای برنامه روی سرور، پوشه را ایجاد کرده و مجوزهای لازم را تنظیم کنید."
//    );
//}

// ثبت Data Protection با ذخیره دائمی و رمزنگاری کلیدها
builder.Services.AddDataProtection()
    .SetApplicationName("AttendanceStudent")
    .PersistKeysToFileSystem(new DirectoryInfo(dataProtectionKeysPath))
    .ProtectKeysWithDpapi(protectToLocalMachine: true);

// ==============================
// Forwarded Headers (برای IP واقعی در هاست)
// ==============================
builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});

builder.Services.AddHttpContextAccessor();

// ==============================
// Identity (ONLY ONCE) - AppUser
// ==============================
builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = true;
    options.Password.RequireLowercase = true;
    options.Password.RequireUppercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequiredLength = 6;

    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);

    options.User.RequireUniqueEmail = false;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

builder.Services.AddRazorPages();

// Cookie settings
// تنظیمات جدید برای دریافت کدهای دریافتی از سرور و نمایش به صورت عدد
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.AccessDeniedPath = "/Account/AccessDenied";

    options.Cookie.Name = "Attendance.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Strict;

    options.SlidingExpiration = true;
    options.ExpireTimeSpan = TimeSpan.FromHours(8);

    options.Events.OnRedirectToLogin = ctx =>
    {
        // اگر درخواست API یا AJAX بود => به جای Redirect، کد وضعیت بده
        var isApi = ctx.Request.Path.StartsWithSegments("/api");
        var isAjax = string.Equals(ctx.Request.Headers["X-Requested-With"], "XMLHttpRequest",
            StringComparison.OrdinalIgnoreCase);

        if (isApi || isAjax)
        {
            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
            return Task.CompletedTask;
        }

        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };

    options.Events.OnRedirectToAccessDenied = ctx =>
    {
        // برای AJAX هم Redirect نکن
        var isApi = ctx.Request.Path.StartsWithSegments("/api");
        var isAjax = string.Equals(ctx.Request.Headers["X-Requested-With"], "XMLHttpRequest",
            StringComparison.OrdinalIgnoreCase);

        if (isApi || isAjax)
        {
            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
            return Task.CompletedTask;
        }

        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
});

// HSTS
builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365);
    options.IncludeSubDomains = true;
    options.Preload = true;
});

// ==============================
// Localization (fa-IR)
// ==============================
builder.Services.AddLocalization();
var supportedCultures = new[] { new CultureInfo("fa-IR") };

builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture("fa-IR");
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedCultures;
});

// ==============================
// Other services
// ==============================
builder.Services.AddMemoryCache();
builder.Services.AddScoped<FileService>();

builder.Services.AddSignalR();

// HTTPS redirection settings (اختیاری)
//builder.Services.AddHttpsRedirection(options =>
//{
//    options.RedirectStatusCode = StatusCodes.Status308PermanentRedirect;
//    options.HttpsPort = 443;
//});

// ==============================
// Session
// ==============================
builder.Services.AddSession(options =>
{
    options.IdleTimeout = TimeSpan.FromHours(8);
    options.Cookie.HttpOnly = true;
    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
    options.Cookie.SameSite = SameSiteMode.Lax;
});

// ==============================
// SMS Service (Kavenegar)
// ==============================
builder.Services.Configure<SMSSettings>(builder.Configuration.GetSection("Kavenegar"));
builder.Services.AddHttpClient(nameof(KavenegarSmsSender)).SetHandlerLifetime(TimeSpan.FromMinutes(2));
builder.Services.AddScoped<ISmsSender, KavenegarSmsSender>();

// ==============================
// Audit Filter
// ==============================
builder.Services.AddScoped<AuditActionFilter>();

// ==============================
// MVC + Global Authorize + Register Audit Filter
// ==============================
builder.Services.AddControllersWithViews(options =>
{
    var policy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();

    options.Filters.Add(new AuthorizeFilter(policy));

    // این خط باعث می‌شود AuditActionFilter واقعاً اجرا شود
    options.Filters.AddService<AuditActionFilter>();
});

// ==============================
// CORS (اگر واقعاً لازم داری)
// ==============================
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowLocal", policy =>
        policy
            .WithOrigins("https://localhost:7063", "https://localhost:44357")
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials());
});

// =============================================================
// Attendance-PDF v1.0
// Session PDF Report Service
// =============================================================

builder.Services.AddScoped<ISessionPdfService, SessionPdfService>();

// =============================================================
// Attendance-DateTimeService
// Central DateTime Infrastructure
// =============================================================

builder.Services.AddSingleton<TimeProvider>(TimeProvider.System);

builder.Services.AddSingleton<IDateTimeService, DateTimeService>();

// =============================================================
// Attendance-Mobile v1.0
// API-02.2 - JWT Token Service
// =============================================================

builder.Services.AddScoped<IJwtTokenService, JwtTokenService>();

// =============================================================
// Mobile OTP Settings
// Attendance-Mobile v1.0
// API-04.3.2 - OTP Settings & Configuration
// =============================================================

builder.Services.AddOptions<MobileOtpSettings>().Bind(
                builder.Configuration.GetRequiredSection(
                    MobileOtpSettings.SectionName))
            .ValidateDataAnnotations()
            .Validate(
                settings =>
                {
                    if (string.IsNullOrWhiteSpace(settings.SecretKey))
                    {
                        return false;
                    }

                    var keyBuffer = new byte[32];

                    try
                    {
                        return Convert.TryFromBase64String(
                                   settings.SecretKey,
                                   keyBuffer,
                                   out var bytesWritten)
                               && bytesWritten == 32;
                    }
                    finally
                    {
                        System.Security.Cryptography.CryptographicOperations
                            .ZeroMemory(keyBuffer);
                    }
                },
                "MobileOtpSettings:SecretKey must be a valid " +
                "Base64-encoded 256-bit cryptographic key.")
            .Validate(
                settings =>
                    settings.ResendIntervalSeconds
                        <= settings.ExpirationSeconds,
                "Mobile OTP resend interval must not exceed " +
                "the OTP expiration time.")
            .Validate(
                settings =>
                    settings.MaxRequestsPerIp
                        >= settings.MaxRequestsPerPhone,
                "Mobile OTP IP request limit must not be lower " +
                "than the phone request limit.")
            .Validate(
                settings =>
                    settings.MaxFailedVerificationsPerPhone
                        >= settings.MaxVerificationAttempts
                    &&
                    settings.MaxFailedVerificationsPerIp
                        >= settings.MaxFailedVerificationsPerPhone,
                "Mobile OTP aggregate verification limits are invalid.")
            .ValidateOnStart();

// =============================================================
// Attendance-Mobile v1.0
// API-04.3.6 - OTP Cryptographic Service
// =============================================================

builder.Services.AddScoped<
    Attendance.Web.Services.Authentication.IMobileOtpCryptographicService,
    Attendance.Web.Services.Authentication.MobileOtpCryptographicService>();

// =============================================================
// Attendance-Mobile v1.0
// API-04.3.7.1 - Mobile Phone Normalization Service
// =============================================================

builder.Services.AddSingleton<
    Attendance.Web.Services.Authentication.IMobilePhoneNormalizer,
    Attendance.Web.Services.Authentication.MobilePhoneNormalizer>();

// =============================================================
// Attendance-Mobile v1.0
// API-04.3.7.6 - Mobile OTP Dependency Injection
// =============================================================

// -------------------------------------------------------------
// Mobile OTP Request Security Policy
// -------------------------------------------------------------

builder.Services.AddScoped<IMobileOtpRequestSecurityPolicy, MobileOtpRequestSecurityPolicy>();


// -------------------------------------------------------------
// Mobile OTP SMS Delivery Service
// -------------------------------------------------------------

builder.Services.AddScoped<IMobileOtpSmsDeliveryService,MobileOtpSmsDeliveryService>();


// -------------------------------------------------------------
// Mobile OTP Challenge Lifecycle Service
// -------------------------------------------------------------

builder.Services.AddScoped<IMobileOtpChallengeService, MobileOtpChallengeService>();

// =============================================================
// End Mobile OTP Dependency Injection
// =============================================================

// =============================================================
// Attendance-Mobile v1.0
// API-04.3.9 - OTP Rate Limiting and Verification Orchestration
// =============================================================

builder.Services.AddScoped<
    IMobileOtpRateLimitService,
    MobileOtpRateLimitService>();

builder.Services.AddScoped<
    MobileOtpVerificationService>();

builder.Services.AddScoped<
    IMobileOtpVerificationService,
    RateLimitedMobileOtpVerificationService>();

// =============================================================
// END: OTP Rate Limiting and Verification Orchestration
// =============================================================

// =============================================================
// Build Application
// =============================================================

var app = builder.Build();

// =============================================================
// Attendance-Mobile v1.0
// API-04.3.7.7 - Temporary OTP Integration Validation
// Development Environment Only
// =============================================================

//if (app.Environment.IsDevelopment())
//{
//    using var otpValidationScope =
//        app.Services.CreateScope();

//    var otpServices =
//        otpValidationScope.ServiceProvider;


//    // ---------------------------------------------------------
//    // Resolve Mobile Phone Normalizer
//    // ---------------------------------------------------------

//    _ = otpServices.GetRequiredService<
//        IMobilePhoneNormalizer>();


//    // ---------------------------------------------------------
//    // Resolve OTP Cryptographic Service
//    // ---------------------------------------------------------

//    _ = otpServices.GetRequiredService<
//        IMobileOtpCryptographicService>();


//    // ---------------------------------------------------------
//    // Resolve OTP Request Security Policy
//    // ---------------------------------------------------------

//    _ = otpServices.GetRequiredService<
//        IMobileOtpRequestSecurityPolicy>();


//    // ---------------------------------------------------------
//    // Resolve OTP SMS Delivery Service
//    // ---------------------------------------------------------

//    _ = otpServices.GetRequiredService<
//        IMobileOtpSmsDeliveryService>();


//    // ---------------------------------------------------------
//    // Resolve OTP Challenge Lifecycle Service
//    // ---------------------------------------------------------

//    _ = otpServices.GetRequiredService<
//        IMobileOtpChallengeService>();


//    // ---------------------------------------------------------
//    // Integration Validation Result
//    // ---------------------------------------------------------

//    app.Logger.LogInformation(
//        "[Attendance-Mobile] API-04.3.7.7: " +
//        "All mobile OTP services resolved successfully."
//    );
//}

// =============================================================
// End Temporary OTP Integration Validation
// =============================================================

// ==============================
// Pipeline
// ==============================
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// خیلی مهم: قبل از هر چیزی که IP می‌خواند
app.UseForwardedHeaders();

app.UseStaticFiles();

// ==============================
// Security Headers + CSP
// ==============================
app.Use(async (context, next) =>
{
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
    context.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    context.Response.Headers["Permissions-Policy"] =
        "geolocation=(), microphone=(), camera=(), payment=(), usb=()";

    // تشخیص لوکال
    var host = context.Request.Host.Host?.ToLowerInvariant() ?? "";
    var isLocalhost =
        host == "localhost" ||
        host == "127.0.0.1" ||
        host == "::1";

    var connectSrc = isLocalhost
        ? "connect-src 'self' https: http: wss: ws:;"
        : "connect-src 'self' https: wss:;";

    var csp =
        "default-src 'self'; " +
        "base-uri 'self'; " +
        "object-src 'none'; " +
        "frame-ancestors 'self'; " +
        "img-src 'self' data: blob:; " +
        "font-src 'self' data: https:; " +
        "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://cdnjs.cloudflare.com; " +
        "script-src 'self' 'unsafe-inline' 'unsafe-eval' https://cdn.jsdelivr.net https://cdnjs.cloudflare.com; " +
        connectSrc;

    context.Response.Headers["Content-Security-Policy"] = csp;

    await next();
});

// Localization middleware
var locOptions = app.Services
    .GetService<Microsoft.Extensions.Options.IOptions<RequestLocalizationOptions>>()?.Value;

if (locOptions != null)
{
    app.UseRequestLocalization(locOptions);
}

app.UseRouting();
app.UseSession();
app.UseCors("AllowLocal");
app.UseAuthentication();

// =====================================================
// Session Timeout Middleware
// موقتاً فقط در Development برای تست
// =====================================================

if (app.Environment.IsDevelopment())
{
    app.UseMiddleware<UserSessionTimeoutMiddleware>();
}

app.UseAuthorization();

// Seed users/roles
await IdentitySeeder.SeedAsync(app.Services, app.Configuration);

// صفحه پیش‌فرض
app.MapGet("/", async (HttpContext ctx) =>
{
    if (ctx.User?.Identity?.IsAuthenticated == true)
        ctx.Response.Redirect("/Home/Index");
    else
        ctx.Response.Redirect("/Account/Login");

    await Task.CompletedTask;
});

// SignalR Hub
app.MapHub<StudentsHub>("/hubs/studentHub");

app.MapRazorPages();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();

