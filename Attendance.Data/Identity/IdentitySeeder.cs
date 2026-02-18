using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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

            string[] roles = ["Developer", "Admin", "User"];
            foreach (var r in roles)
            {
                if (!await roleManager.RoleExistsAsync(r))
                    await roleManager.CreateAsync(new IdentityRole(r));
            }

            // -------------------------------- Developer --------------------------------
            var devUser = config["Seed:Developer:UserName"] ?? "nextlab";
            var devPass = config["Seed:Developer:Password"] ?? "a@Dmin3690";
            var devPhone = config["Seed:Developer:PhoneNumber"];

            var developer = await userManager.FindByNameAsync(devUser);
            if (developer == null)
            {
                developer = new AppUser
                {
                    UserName = devUser,
                    PhoneNumber = devPhone,
                    PhoneNumberConfirmed = string.IsNullOrWhiteSpace(devPhone) ? true : false
                };

                var createRes = await userManager.CreateAsync(developer, devPass);
                if (!createRes.Succeeded)
                {
                    var err = string.Join(" | ", createRes.Errors.Select(e => e.Description));
                    throw new Exception("Seed Developer failed: " + err);
                }
            }

            if (!await userManager.IsInRoleAsync(developer, "Developer"))
                await userManager.AddToRoleAsync(developer, "Developer");

            // -------------------------------- Admin --------------------------------
            var adminUser = config["Seed:Admin:UserName"] ?? "admin";
            var adminPass = config["Seed:Admin:Password"] ?? "admin5805";
            var adminPhone = config["Seed:Admin:PhoneNumber"];

            var admin = await userManager.FindByNameAsync(adminUser);
            if (admin == null)
            {
                admin = new AppUser
                {
                    UserName = adminUser,
                    PhoneNumber = adminPhone,
                    PhoneNumberConfirmed = string.IsNullOrWhiteSpace(adminPhone) ? true : false
                };

                var createRes = await userManager.CreateAsync(admin, adminPass);
                if (!createRes.Succeeded)
                {
                    var err = string.Join(" | ", createRes.Errors.Select(e => e.Description));
                    throw new Exception("Seed Administrator failed: " + err);
                }
            }

            // ✅ اینجا مهم بود: نقش Admin باید به خود admin داده شود
            if (!await userManager.IsInRoleAsync(admin, "Admin"))
                await userManager.AddToRoleAsync(admin, "Admin");
        }
    }
}
