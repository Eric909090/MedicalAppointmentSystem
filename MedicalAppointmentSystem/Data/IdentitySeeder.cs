using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace MedicalAppointmentSystem.Data;

public class SeedUser
{
    public string Email { get; set; } = "";
    public string Password { get; set; } = "";
    public string Role { get; set; } = AppRoles.Patient;
}

/// <summary>Creates the Patient/Admin roles and the demo accounts listed under "SeedUsers" in configuration.</summary>
public static class IdentitySeeder
{
    public static async Task SeedAsync(IServiceProvider services, IConfiguration config, bool migrate, bool seedUsers)
    {
        using var scope = services.CreateScope();
        var sp = scope.ServiceProvider;
        var logger = sp.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(IdentitySeeder));

        if (migrate)
            await MigrateAsync(sp.GetRequiredService<ApplicationDbContext>(), logger);

        var roles = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in new[] { AppRoles.Patient, AppRoles.Admin })
            if (!await roles.RoleExistsAsync(role))
                await roles.CreateAsync(new IdentityRole(role));

        if (!seedUsers) return;

        var users = sp.GetRequiredService<UserManager<IdentityUser>>();
        foreach (var seed in config.GetSection("SeedUsers").Get<List<SeedUser>>() ?? new())
        {
            if (string.IsNullOrWhiteSpace(seed.Email) || await users.FindByEmailAsync(seed.Email) is not null)
                continue;

            var user = new IdentityUser { UserName = seed.Email, Email = seed.Email, EmailConfirmed = true };
            var created = await users.CreateAsync(user, seed.Password);
            if (created.Succeeded)
                await users.AddToRoleAsync(user, seed.Role);
            else
                logger.LogWarning("Could not seed {Email}: {Errors}", seed.Email,
                    string.Join("; ", created.Errors.Select(e => e.Description)));
        }
    }

    /// <summary>
    /// The MVC app and the API share one database and are usually started together. On an empty server both would try
    /// to CREATE DATABASE at once and the loser would crash, so the MVC app first gives the API a moment to create it,
    /// then retries if it still collides (SQL error 1801 "database already exists").
    /// </summary>
    private static async Task MigrateAsync(ApplicationDbContext db, ILogger logger)
    {
        for (var waited = 0; waited < 20 && !await db.Database.CanConnectAsync(); waited++)
            await Task.Delay(TimeSpan.FromSeconds(1));

        for (var attempt = 1; ; attempt++)
        {
            try
            {
                await db.Database.MigrateAsync();
                return;
            }
            catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number == 1801 && attempt < 5)
            {
                logger.LogInformation("Database was being created by the API at the same time; retrying the Identity migration.");
                await Task.Delay(TimeSpan.FromSeconds(2));
            }
        }
    }
}
