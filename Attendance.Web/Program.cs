using Attendance.Data.Conext;
using Attendance.Data.Identity;
using Attendance.Web.Hubs;
using Attendance.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.EntityFrameworkCore;
using PayamakCore;
using System.Globalization;

var builder = WebApplication.CreateBuilder(args);

// ==============================
// DbContext
// ==============================
builder.Services.AddDbContext<ApplicationDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("DefaultConnection")));

builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;

    // اگر هاستت مشخصه، بهتره KnownProxies / KnownNetworks تعریف کنی
    // فعلاً برای شروع می‌تونیم Clear کنیم تا جلو IP قفل نشه:
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});
builder.Services.AddHttpContextAccessor();

// ==============================
// Identity (ONLY ONCE) - AppUser
// ==============================
builder.Services.AddIdentity<AppUser, IdentityRole>(options =>
    {
        // Password policy
        options.Password.RequireDigit = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireUppercase = false;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequiredLength = 6;

        // Lockout policy
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);

        // چون فعلاً احراز هویت بر اساس ایمیل نداریم
        options.User.RequireUniqueEmail = false;
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders();

// اگر از صفحات آماده Identity UI استفاده می‌کنی (Login/Register آماده):
// این خط را نگه دار. اگر خودت صفحه Login داری و UI پیش‌فرض نمی‌خواهی، می‌تونی حذفش کنی.
builder.Services.AddRazorPages();

// Cookie settings (Security)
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
        if (ctx.Request.Path.StartsWithSegments("/api"))
        {
            ctx.Response.StatusCode = 401;
            return Task.CompletedTask;
        }
        ctx.Response.Redirect(ctx.RedirectUri);
        return Task.CompletedTask;
    };
});

// هستیم HSTS در زمانی که بخواهیم بر روی دامنه واقعی پروژه اجرا شود، نیازمند اجرای سرویس امنیتی 
builder.Services.AddHsts(options =>
{
    options.MaxAge = TimeSpan.FromDays(365);
    options.IncludeSubDomains = true;
    options.Preload = true;
});

// ==============================
// MVC
// ==============================
builder.Services.AddControllersWithViews();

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
builder.Services.AddScoped<Attendance.Web.Services.FileService>();

// SignalR
builder.Services.AddSignalR();

// HTTPS Port اجباری کردن کاربر به بازشدن سایت با
builder.Services.AddHttpsRedirection(options =>
{
    options.RedirectStatusCode = StatusCodes.Status308PermanentRedirect;
    options.HttpsPort = 443;
});

// ها در برنامه Post Method امن کردن کلیه عملیات 
builder.Services.AddControllersWithViews(options =>
{
    var policy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
    options.Filters.Add(new AuthorizeFilter(policy));
});

//builder.Services.AddControllersWithViews(options =>
//{
//    options.Filters.Add(new AutoValidateAntiforgeryTokenAttribute());
//});

// رجیستر کردن سرویس های پیامکی کاوه نگار
builder.Services.Configure<SMSSettings>(builder.Configuration.GetSection("Kavenegar"));
builder.Services.AddHttpClient(nameof(KavenegarSmsSender)).SetHandlerLifetime(TimeSpan.FromMinutes(2));
builder.Services.AddScoped<ISmsSender, KavenegarSmsSender>();

// رجیستر کردن سرویس های پیامکی ملی پیامک
//builder.Services.Configure<SMSSettings>(builder.Configuration.GetSection("Melipayamak"));
//builder.Services.AddHttpClient(nameof(MelipayamakSmsSender)).SetHandlerLifetime(TimeSpan.FromMinutes(2));
//builder.Services.AddScoped<ISmsSender, MelipayamakSmsSender>();
//builder.Services.AddPayamakService();


builder.Services.Configure<ForwardedHeadersOptions>(options =>
{
    options.ForwardedHeaders =
        ForwardedHeaders.XForwardedFor |
        ForwardedHeaders.XForwardedProto;

    // اگر پروکسی/لودبالانسر داری و IPهاش رو نمی‌دونی،
    // این دو خط باعث میشه بلاک نشه (در اکثر هاست‌ها لازم میشه)
    options.KnownNetworks.Clear();
    options.KnownProxies.Clear();
});


// CORS (اگر واقعاً cross-origin داری)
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

//  .نکنیم HTTPS برای زمانی که میخواهیم کاربر را اجبار به بازکردن پورت 
//app.UseHttpsRedirection();

app.UseStaticFiles();

// ===== Security Headers + CSP (single middleware) =====
app.Use(async (context, next) =>
{
    // جلوگیری از MIME sniffing
    context.Response.Headers["X-Content-Type-Options"] = "nosniff";

    // جلوگیری از Clickjacking
    // فقط SAMEORIGIN یا DENY معتبر است
    context.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";

    // محدود کردن ارسال referrer
    context.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";

    // Permissions Policy (نام قبلی Feature-Policy)
    context.Response.Headers["Permissions-Policy"] =
        "geolocation=(), microphone=(), camera=(), payment=(), usb=()";

    // ---- CSP ----
    if (app.Environment.IsDevelopment())
    {
        // Dev: برای inline scriptها و ابزارهای توسعه (hot reload / browser refresh) آزادتر
        context.Response.Headers["Content-Security-Policy"] =
            "default-src 'self'; " +
            "base-uri 'self'; " +
            "object-src 'none'; " +
            "frame-ancestors 'self'; " +
            "img-src 'self' data: blob:; " +
            "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://cdnjs.cloudflare.com; " +
            "script-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://cdnjs.cloudflare.com; " +
            "connect-src 'self' https: wss: ws: http:;";
    }
    else
    {
        // Prod: سخت‌گیرانه‌تر (بدون unsafe-inline در script)
        context.Response.Headers["Content-Security-Policy"] =
            "default-src 'self'; " +
            "base-uri 'self'; " +
            "object-src 'none'; " +
            "frame-ancestors 'self'; " +
            "img-src 'self' data: blob:; " +
            "style-src 'self' 'unsafe-inline' https://cdn.jsdelivr.net https://cdnjs.cloudflare.com; " +
            "script-src 'self' https://cdn.jsdelivr.net https://cdnjs.cloudflare.com; " +
            "connect-src 'self' https: wss:;";
    }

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

// CORS باید بین UseRouting و UseAuthentication/Authorization باشد
app.UseCors("AllowLocal");
app.UseForwardedHeaders();
app.UseAuthentication();

//  ساخت حسابهای کاربری به ظور پیش فرض در پایگاه داده بر اساس: 
await IdentitySeeder.SeedAsync(app.Services, app.Configuration);

app.MapGet("/", async (HttpContext ctx) =>
{
    if (ctx.User?.Identity?.IsAuthenticated == true)
    {
        ctx.Response.Redirect("/Home/Index");
    }
    else
    {
        ctx.Response.Redirect("/Account/Login");
    }
    await Task.CompletedTask;
});
app.UseAuthorization();

// SignalR Hub
app.MapHub<StudentsHub>("/hubs/studentHub");

// اگر RazorPages (Identity UI) را فعال نگه داشتی:
app.MapRazorPages();

// MVC routes
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
