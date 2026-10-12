using Attendance.Data.Conext;
using Attendance.Data.Identity;
using Attendance.Web.Filters;
using Attendance.Web.Hubs;
using Attendance.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

var builder = WebApplication.CreateBuilder(args);

// ==============================
// DbContext
// ==============================
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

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
if (builder.Environment.IsDevelopment())
{
    Directory.CreateDirectory(dataProtectionKeysPath);
}
else if (!Directory.Exists(dataProtectionKeysPath))
{
    throw new DirectoryNotFoundException(
        $"پوشه Data Protection یافت نشد: {dataProtectionKeysPath}. " +
        "پیش از اجرای برنامه روی سرور، پوشه را ایجاد کرده و مجوزهای لازم را تنظیم کنید."
    );
}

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

var app = builder.Build();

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
//using Attendance.Data.Conext;
//using Attendance.Data.Identity;
//using Attendance.Web.Filters;
//using Attendance.Web.Hubs;
//using Attendance.Web.Services;
//using Microsoft.AspNetCore.Authorization;
//using Microsoft.AspNetCore.HttpOverrides;
//using Microsoft.AspNetCore.Identity;
//using Microsoft.AspNetCore.Localization;
//using Microsoft.AspNetCore.Mvc.Authorization;
//using Microsoft.EntityFrameworkCore;
//using System.Globalization;

//var builder = WebApplication.CreateBuilder(args);

//// ==============================
//// DbContext
//// ==============================
//builder.Services.AddDbContext<ApplicationDbContext>(options =>
//    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

//// ==============================
//// Forwarded Headers (برای IP واقعی در هاست)
//// ==============================
//builder.Services.Configure<ForwardedHeadersOptions>(options =>
//{
//    options.ForwardedHeaders =
//        ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

//    options.KnownNetworks.Clear();
//    options.KnownProxies.Clear();
//});

//builder.Services.AddHttpContextAccessor();

//// ==============================
//// Identity (ONLY ONCE) - AppUser
//// ==============================
//builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
//{
//    options.Password.RequireDigit = true;
//    options.Password.RequireLowercase = true;
//    options.Password.RequireUppercase = false;
//    options.Password.RequireNonAlphanumeric = false;
//    options.Password.RequiredLength = 6;

//    options.Lockout.MaxFailedAccessAttempts = 5;
//    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);

//    options.User.RequireUniqueEmail = false;
//})
//.AddEntityFrameworkStores<ApplicationDbContext>()
//.AddDefaultTokenProviders();

//builder.Services.AddRazorPages();

//// Cookie settings
//// تنیظیمات جدید برای دریافت کد های دریافتی از سرور و نمیش به صورت عدد
//builder.Services.ConfigureApplicationCookie(options =>
//{
//    options.LoginPath = "/Account/Login";
//    options.AccessDeniedPath = "/Account/AccessDenied";

//    options.Cookie.Name = "Attendance.Auth";
//    options.Cookie.HttpOnly = true;
//    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
//    options.Cookie.SameSite = SameSiteMode.Strict;

//    options.SlidingExpiration = true;
//    options.ExpireTimeSpan = TimeSpan.FromHours(8);

//    options.Events.OnRedirectToLogin = ctx =>
//    {
//        // ✅ اگر درخواست API یا AJAX بود => به جای Redirect، کد وضعیت بده
//        var isApi = ctx.Request.Path.StartsWithSegments("/api");
//        var isAjax = string.Equals(ctx.Request.Headers["X-Requested-With"], "XMLHttpRequest",
//            StringComparison.OrdinalIgnoreCase);

//        if (isApi || isAjax)
//        {
//            ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
//            return Task.CompletedTask;
//        }

//        ctx.Response.Redirect(ctx.RedirectUri);
//        return Task.CompletedTask;
//    };

//    options.Events.OnRedirectToAccessDenied = ctx =>
//    {
//        // ✅ برای AJAX هم Redirect نکن
//        var isApi = ctx.Request.Path.StartsWithSegments("/api");
//        var isAjax = string.Equals(ctx.Request.Headers["X-Requested-With"], "XMLHttpRequest",
//            StringComparison.OrdinalIgnoreCase);

//        if (isApi || isAjax)
//        {
//            ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
//            return Task.CompletedTask;
//        }

//        ctx.Response.Redirect(ctx.RedirectUri);
//        return Task.CompletedTask;
//    };
//});

//// HSTS
//builder.Services.AddHsts(options =>
//{
//    options.MaxAge = TimeSpan.FromDays(365);
//    options.IncludeSubDomains = true;
//    options.Preload = true;
//});

//// ==============================
//// Localization (fa-IR)
//// ==============================
//builder.Services.AddLocalization();
//var supportedCultures = new[] { new CultureInfo("fa-IR") };

//builder.Services.Configure<RequestLocalizationOptions>(options =>
//{
//    options.DefaultRequestCulture = new RequestCulture("fa-IR");
//    options.SupportedCultures = supportedCultures;
//    options.SupportedUICultures = supportedCultures;
//});

//// ==============================
//// Other services
//// ==============================
//builder.Services.AddMemoryCache();
//builder.Services.AddScoped<FileService>();

//builder.Services.AddSignalR();

//// HTTPS redirection settings (اختیاری)
////builder.Services.AddHttpsRedirection(options =>
////{
////    options.RedirectStatusCode = StatusCodes.Status308PermanentRedirect;
////    options.HttpsPort = 443;
////});

//// ==============================
//// Session
//// ==============================
//builder.Services.AddSession(options =>
//{
//    options.IdleTimeout = TimeSpan.FromHours(8);
//    options.Cookie.HttpOnly = true;
//    options.Cookie.SecurePolicy = CookieSecurePolicy.Always;
//    options.Cookie.SameSite = SameSiteMode.Lax;
//});

//// ==============================
//// SMS Service (Kavenegar)
//// ==============================
//builder.Services.Configure<SMSSettings>(builder.Configuration.GetSection("Kavenegar"));
//builder.Services.AddHttpClient(nameof(KavenegarSmsSender)).SetHandlerLifetime(TimeSpan.FromMinutes(2));
//builder.Services.AddScoped<ISmsSender, KavenegarSmsSender>();

//// ==============================
//// Audit Filter
//// ==============================
//builder.Services.AddScoped<AuditActionFilter>();

//// ==============================
//// MVC + Global Authorize + Register Audit Filter
//// ==============================
//builder.Services.AddControllersWithViews(options =>
//{
//    var policy = new AuthorizationPolicyBuilder()
//        .RequireAuthenticatedUser()
//        .Build();

//    options.Filters.Add(new AuthorizeFilter(policy));

//    // ✅ این خط باعث میشه AuditActionFilter واقعاً اجرا بشه
//    options.Filters.AddService<AuditActionFilter>();
//});

//// ==============================
//// CORS (اگر واقعاً لازم داری)
//// ==============================
//builder.Services.AddCors(options =>
//{
//    options.AddPolicy("AllowLocal", policy =>
//        policy
//            .WithOrigins("https://localhost:7063", "https://localhost:44357")
//            .AllowAnyHeader()
//            .AllowAnyMethod()
//            .AllowCredentials());
//});

//var app = builder.Build();

//// ==============================
//// Pipeline
//// ==============================
//if (!app.Environment.IsDevelopment())
//{
//    app.UseExceptionHandler("/Home/Error");
//    app.UseHsts();
//}

//// ✅ خیلی مهم: قبل از هر چیزی که IP می‌خونه
//app.UseForwardedHeaders();

//app.UseStaticFiles();

//// ✅ Security Headers + CSP (Smart for Localhost + Strict for Host)
//app.Use(async (context, next) =>
//{
//    context.Response.Headers["X-Content-Type-Options"] = "nosniff";
//    context.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
//    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
//    context.Response.Headers["Permissions-Policy"] =
//        "geolocation=(), microphone=(), camera=(), payment=(), usb=()";

//    // تشخیص لوکال (هم localhost و هم 127.0.0.1 و هم ::1)
//    var host = context.Request.Host.Host?.ToLowerInvariant() ?? "";
//    var isLocalhost =
//        host == "localhost" ||
//        host == "127.0.0.1" ||
//        host == "::1";

//    // connect-src:
//    // - روی لوکال: اجازه http/ws برای BrowserLink/Dev tools
//    // - روی هاست: فقط https/wss
//    var connectSrc = isLocalhost
//        ? "connect-src 'self' https: http: wss: ws:;"
//        : "connect-src 'self' https: wss:;";

//    // اگر از CDN برای SweetAlert/SignalR/CDNJS/JSDelivr استفاده می‌کنی:
//    // (اگر هیچ CDN نداری، می‌تونی این دوتا دامنه را حذف کنی)
//    var csp =
//        "default-src 'self'; " +
//        "base-uri 'self'; " +
//        "object-src 'none'; " +
//        "frame-ancestors 'self'; " +
//        "img-src 'self' data: blob:; " +
//        "font-src 'self' data: https:; " +
//        "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://cdnjs.cloudflare.com; " +
//        "script-src 'self' 'unsafe-inline' 'unsafe-eval' https://cdn.jsdelivr.net https://cdnjs.cloudflare.com; " +
//        connectSrc;

//    context.Response.Headers["Content-Security-Policy"] = csp;

//    await next();
//});

//// Localization middleware
//var locOptions = app.Services
//    .GetService<Microsoft.Extensions.Options.IOptions<RequestLocalizationOptions>>()?.Value;

//if (locOptions != null)
//{
//    app.UseRequestLocalization(locOptions);
//}

//app.UseRouting();
//app.UseSession();
//app.UseCors("AllowLocal");
//app.UseAuthentication();
//app.UseAuthorization();

//// Seed users/roles
//await IdentitySeeder.SeedAsync(app.Services, app.Configuration);

//// صفحه پیشفرض
//app.MapGet("/", async (HttpContext ctx) =>
//{
//    if (ctx.User?.Identity?.IsAuthenticated == true)
//        ctx.Response.Redirect("/Home/Index");
//    else
//        ctx.Response.Redirect("/Account/Login");

//    await Task.CompletedTask;
//});

//// SignalR Hub
//app.MapHub<StudentsHub>("/hubs/studentHub");

//app.MapRazorPages();

//app.MapControllerRoute(
//    name: "default",
//    pattern: "{controller=Home}/{action=Index}/{id?}");

//app.Run();
