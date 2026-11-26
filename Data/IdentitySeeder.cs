using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using STM.Models;

namespace STM.Data;

public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider rootProvider)
    {
        using var scope = rootProvider.CreateScope();
        var sp = scope.ServiceProvider;
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger("IdentitySeeder");

        try
        {
            var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = sp.GetRequiredService<UserManager<IdentityUser>>();
            var db = sp.GetRequiredService<AppDbContext>();
            var config = sp.GetRequiredService<IConfiguration>();

            foreach (var role in new[] { Roles.Admin, Roles.User })
                if (!await roleManager.RoleExistsAsync(role))
                    await roleManager.CreateAsync(new IdentityRole(role));

            await SeedUserAsync(userManager, db, logger,
                config["Seed:AdminEmail"] ?? "admin@smarttravel.com", "Site Admin",
                config["Seed:AdminPassword"], Roles.Admin);

            await SeedUserAsync(userManager, db, logger,
                config["Seed:UserEmail"] ?? "demo@smarttravel.com", "Demo Traveller",
                config["Seed:UserPassword"], Roles.User);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Identity seeding failed. Were the AspNet* tables and your 11 tables created in SmartTravelPlanner?");
        }
    }

    private static async Task SeedUserAsync(UserManager<IdentityUser> userManager, AppDbContext db, ILogger logger,
        string email, string fullName, string? password, string role)
    {
        var user = await userManager.FindByEmailAsync(email);

        if (user == null)
        {
            if (string.IsNullOrWhiteSpace(password))
            {
                logger.LogWarning("No seed password configured for {Email}; skipping. Set it in User Secrets.", email);
                return;
            }

            user = new IdentityUser { UserName = email, Email = email, EmailConfirmed = true };
            var created = await userManager.CreateAsync(user, password);
            if (!created.Succeeded)
            {
                logger.LogError("Could not seed {Email}: {Errors}", email,
                    string.Join("; ", created.Errors.Select(e => e.Description)));
                return;
            }
        }

        if (!await userManager.IsInRoleAsync(user, role))
            await userManager.AddToRoleAsync(user, role);

        if (!await db.AppUsers.AnyAsync(u => u.IdentityUserId == user.Id))
        {
            db.AppUsers.Add(new AppUser { IdentityUserId = user.Id, FullName = fullName, Email = email });
            await db.SaveChangesAsync();
        }
    }
}