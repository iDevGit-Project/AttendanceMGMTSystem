using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace Attendance.Data.Identity
{
    public static class IdentitySeeder
    {
        public static async Task SeedAsync(IServiceProvider sp, IConfiguration config)
        {
            using var scope = sp.CreateScope();

            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

            // ---------------- Roles ----------------
            string[] roles = ["Developer", "Admin", "User"];
            foreach (var r in roles)
            {
                if (!await roleManager.RoleExistsAsync(r))
                {
                    var rr = await roleManager.CreateAsync(new IdentityRole(r));
                    if (!rr.Succeeded)
                        throw new Exception("Create role failed: " + r + " | " + JoinErrors(rr));
                }
            }

            // ---------------- Developer ----------------
            var devUser = (config["Seed:Developer:UserName"] ?? "nextlab").Trim();
            var devPass = (config["Seed:Developer:Password"] ?? "IT@Dmin3690").Trim();
            var devPhoneRaw = config["Seed:Developer:PhoneNumber"] ?? "09171279764";
            var devPhone = NormalizeIranMobileOrNull(devPhoneRaw);

            var dev = await userManager.FindByNameAsync(devUser);
            if (dev == null)
            {
                dev = new AppUser
                {
                    UserName = devUser,
                    PhoneNumber = devPhone,
                    PhoneNumberConfirmed = false
                };

                var createRes = await userManager.CreateAsync(dev, devPass);
                if (!createRes.Succeeded)
                    throw new Exception("Seed Developer failed: " + JoinErrors(createRes));
            }
            else
            {
                // ✅ اگر پسورد تغییر کرده/قدیمی است => ریست کن (علت اصلی مشکل شما)
                await EnsurePasswordAsync(userManager, dev, devPass);

                // PhoneNumber اگر قبلاً خالی بوده، ست کن
                if (!string.IsNullOrWhiteSpace(devPhone) && string.IsNullOrWhiteSpace(dev.PhoneNumber))
                {
                    dev.PhoneNumber = devPhone;
                    dev.PhoneNumberConfirmed = false;

                    var upd = await userManager.UpdateAsync(dev);
                    if (!upd.Succeeded)
                        throw new Exception("Update Developer phone failed: " + JoinErrors(upd));
                }

                // اگر Lockout شده بود، آزادش کن (اختیاری ولی کمک‌کننده)
                await EnsureUnlockedAsync(userManager, dev);
            }

            if (!await userManager.IsInRoleAsync(dev, "Developer"))
            {
                var addRole = await userManager.AddToRoleAsync(dev, "Developer");
                if (!addRole.Succeeded)
                    throw new Exception("Add Developer role failed: " + JoinErrors(addRole));
            }

            // ---------------- Admin ----------------
            var adminUser = (config["Seed:Admin:UserName"] ?? "admin").Trim();
            var adminPass = (config["Seed:Admin:Password"] ?? "mohammad1376#").Trim();
            var adminPhoneRaw = config["Seed:Admin:PhoneNumber"] ?? "09175307710";
            var adminPhone = NormalizeIranMobileOrNull(adminPhoneRaw);

            var admin = await userManager.FindByNameAsync(adminUser);
            if (admin == null)
            {
                admin = new AppUser
                {
                    UserName = adminUser,
                    PhoneNumber = adminPhone,
                    PhoneNumberConfirmed = false
                };

                var createRes = await userManager.CreateAsync(admin, adminPass);
                if (!createRes.Succeeded)
                    throw new Exception("Seed Admin failed: " + JoinErrors(createRes));
            }
            else
            {
                // ✅ پسورد را در صورت اختلاف ریست کن
                await EnsurePasswordAsync(userManager, admin, adminPass);

                if (!string.IsNullOrWhiteSpace(adminPhone) && string.IsNullOrWhiteSpace(admin.PhoneNumber))
                {
                    admin.PhoneNumber = adminPhone;
                    admin.PhoneNumberConfirmed = false;

                    var upd = await userManager.UpdateAsync(admin);
                    if (!upd.Succeeded)
                        throw new Exception("Update Admin phone failed: " + JoinErrors(upd));
                }

                await EnsureUnlockedAsync(userManager, admin);
            }

            if (!await userManager.IsInRoleAsync(admin, "Admin"))
            {
                var addRole = await userManager.AddToRoleAsync(admin, "Admin");
                if (!addRole.Succeeded)
                    throw new Exception("Add Admin role failed: " + JoinErrors(addRole));
            }
        }

        // ✅ اگر پسورد صحیح نیست، ریستش کن (این همان چیزی است که مشکل ورود را 99% حل می‌کند)
        private static async Task EnsurePasswordAsync(UserManager<AppUser> userManager, AppUser user, string desiredPassword)
        {
            // اگر پسورد درست بود کاری نکن
            var ok = await userManager.CheckPasswordAsync(user, desiredPassword);
            if (ok) return;

            // ریست پسورد
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            var reset = await userManager.ResetPasswordAsync(user, token, desiredPassword);

            if (!reset.Succeeded)
                throw new Exception($"ResetPassword failed for user '{user.UserName}': " + JoinErrors(reset));
        }

        private static async Task EnsureUnlockedAsync(UserManager<AppUser> userManager, AppUser user)
        {
            if (!await userManager.IsLockedOutAsync(user)) return;

            var r1 = await userManager.SetLockoutEndDateAsync(user, null);
            if (!r1.Succeeded)
                throw new Exception($"Unlock user failed for '{user.UserName}': " + JoinErrors(r1));

            await userManager.ResetAccessFailedCountAsync(user);
        }

        private static string JoinErrors(IdentityResult res)
            => string.Join(" | ", res.Errors.Select(e => e.Description));

        private static string? NormalizeIranMobileOrNull(string? input)
        {
            if (string.IsNullOrWhiteSpace(input)) return null;

            var s = input.Trim()
                .Replace("۰", "0").Replace("۱", "1").Replace("۲", "2").Replace("۳", "3").Replace("۴", "4")
                .Replace("۵", "5").Replace("۶", "6").Replace("۷", "7").Replace("۸", "8").Replace("۹", "9");

            s = Regex.Replace(s, @"\D", "");

            if (s.StartsWith("0098")) s = "0" + s.Substring(4);
            else if (s.StartsWith("98")) s = "0" + s.Substring(2);

            // انتظار: 09xxxxxxxxx
            if (s.Length == 11 && s.StartsWith("09")) return s;

            return null;
        }
    }

    //public static class IdentitySeeder
    //{
    //    public static async Task SeedAsync(IServiceProvider sp, IConfiguration config)
    //    {
    //        using var scope = sp.CreateScope();

    //        var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
    //        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();

    //        // Roles
    //        string[] roles = ["Developer", "Admin", "User"];
    //        foreach (var r in roles)
    //        {
    //            if (!await roleManager.RoleExistsAsync(r))
    //                await roleManager.CreateAsync(new IdentityRole(r));
    //        }

    //        // ---------------- Developer ----------------
    //        var devUser = config["Seed:Developer:UserName"] ?? "nextlab";
    //        var devPass = config["Seed:Developer:Password"] ?? "IT@Dmin";
    //        var devPhoneRaw = config["Seed:Developer:PhoneNumber"] ?? "09171279764";

    //        var devPhone = NormalizeIranMobileOrNull(devPhoneRaw);

    //        var dev = await userManager.FindByNameAsync(devUser);
    //        if (dev == null)
    //        {
    //            dev = new AppUser
    //            {
    //                UserName = devUser,
    //                PhoneNumber = devPhone,
    //                PhoneNumberConfirmed = false
    //            };

    //            var createRes = await userManager.CreateAsync(dev, devPass);
    //            if (!createRes.Succeeded)
    //            {
    //                var err = string.Join(" | ", createRes.Errors.Select(e => e.Description));
    //                throw new Exception("Seed Developer failed: " + err);
    //            }
    //        }
    //        else
    //        {
    //            // اگر قبلاً ساخته شده ولی PhoneNumber خالی بوده، الان ست کن
    //            if (!string.IsNullOrWhiteSpace(devPhone) && string.IsNullOrWhiteSpace(dev.PhoneNumber))
    //            {
    //                dev.PhoneNumber = devPhone;
    //                dev.PhoneNumberConfirmed = false;
    //                var upd = await userManager.UpdateAsync(dev);
    //                if (!upd.Succeeded)
    //                {
    //                    var err = string.Join(" | ", upd.Errors.Select(e => e.Description));
    //                    throw new Exception("Update Developer phone failed: " + err);
    //                }
    //            }
    //        }

    //        if (!await userManager.IsInRoleAsync(dev, "Developer"))
    //            await userManager.AddToRoleAsync(dev, "Developer");

    //        // ---------------- Admin ----------------
    //        var adminUser = config["Seed:Admin:UserName"] ?? "admin";
    //        var adminPass = config["Seed:Admin:Password"] ?? "mohammad";
    //        var adminPhoneRaw = config["Seed:Admin:PhoneNumber"] ?? "09175307710"; // حتماً ست کن

    //        var adminPhone = NormalizeIranMobileOrNull(adminPhoneRaw);

    //        var admin = await userManager.FindByNameAsync(adminUser);
    //        if (admin == null)
    //        {
    //            admin = new AppUser
    //            {
    //                UserName = adminUser,
    //                PhoneNumber = adminPhone,
    //                PhoneNumberConfirmed = false
    //            };

    //            var createRes = await userManager.CreateAsync(admin, adminPass);
    //            if (!createRes.Succeeded)
    //            {
    //                var err = string.Join(" | ", createRes.Errors.Select(e => e.Description));
    //                throw new Exception("Seed Admin failed: " + err);
    //            }
    //        }
    //        else
    //        {
    //            if (!string.IsNullOrWhiteSpace(adminPhone) && string.IsNullOrWhiteSpace(admin.PhoneNumber))
    //            {
    //                admin.PhoneNumber = adminPhone;
    //                admin.PhoneNumberConfirmed = false;
    //                var upd = await userManager.UpdateAsync(admin);
    //                if (!upd.Succeeded)
    //                {
    //                    var err = string.Join(" | ", upd.Errors.Select(e => e.Description));
    //                    throw new Exception("Update Admin phone failed: " + err);
    //                }
    //            }
    //        }

    //        if (!await userManager.IsInRoleAsync(admin, "Admin"))
    //            await userManager.AddToRoleAsync(admin, "Admin");
    //    }

    //    private static string? NormalizeIranMobileOrNull(string? input)
    //    {
    //        if (string.IsNullOrWhiteSpace(input)) return null;

    //        var s = input.Trim()
    //            .Replace("۰", "0").Replace("۱", "1").Replace("۲", "2").Replace("۳", "3").Replace("۴", "4")
    //            .Replace("۵", "5").Replace("۶", "6").Replace("۷", "7").Replace("۸", "8").Replace("۹", "9");

    //        s = System.Text.RegularExpressions.Regex.Replace(s, @"\D", "");

    //        if (s.StartsWith("0098")) s = "0" + s.Substring(4);
    //        else if (s.StartsWith("98")) s = "0" + s.Substring(2);

    //        // انتظار: 09xxxxxxxxx
    //        if (s.Length == 11 && s.StartsWith("09")) return s;

    //        return null; // اگر فرمت غلط بود، ست نکن
    //    }
    //}
}
