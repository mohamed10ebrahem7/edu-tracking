using EduTracking.Domain;
using EduTracking.Domain.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace EduTracking.Infrastructure.Persistence;

public static class DbInitializer
{
    /// <summary>
    /// Seeds the four roles, a first admin, the starter subject list (English and Arabic names),
    /// and fills search names for older accounts. Safe to run on
    /// every start; skips quietly when migrations have not been applied yet.
    /// </summary>
    public static async Task SeedAsync(IServiceProvider services)
    {
        var logger = services.GetRequiredService<ILogger<ApplicationDbContext>>();
        var db = services.GetRequiredService<ApplicationDbContext>();

        try
        {
            if ((await db.Database.GetPendingMigrationsAsync()).Any())
            {
                logger.LogWarning("Skipping seed: database has pending migrations. Run 'dotnet ef database update'.");
                return;
            }
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Skipping seed: could not reach the database.");
            return;
        }

        await SeedRolesAsync(services);
        await SeedAdminAsync(services, logger);
        await SeedSubjectsAsync(db);
        await FillSearchNamesAsync(db);
    }

    private static async Task SeedRolesAsync(IServiceProvider services)
    {
        var roleManager = services.GetRequiredService<RoleManager<ApplicationRole>>();

        foreach (var role in AppRoles.All)
        {
            if (!await roleManager.RoleExistsAsync(role))
            {
                await roleManager.CreateAsync(new ApplicationRole(role));
            }
        }
    }

    private static async Task SeedAdminAsync(IServiceProvider services, ILogger logger)
    {
        var config = services.GetRequiredService<IConfiguration>().GetSection("SeedAdmin");
        var userName = config["UserName"];
        var password = config["Password"];

        if (string.IsNullOrWhiteSpace(userName) || string.IsNullOrWhiteSpace(password))
        {
            logger.LogInformation("No SeedAdmin configured; skipping admin seed.");
            return;
        }

        var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
        if (await userManager.FindByNameAsync(userName) is not null)
        {
            return;
        }

        var admin = new ApplicationUser
        {
            UserName = userName,
            Email = config["Email"],
            EmailConfirmed = true,
            FullName = config["FullName"] ?? "System Administrator",
            CreatedAtUtc = DateTime.UtcNow,
            MustChangePassword = true
        };

        var result = await userManager.CreateAsync(admin, password);
        if (!result.Succeeded)
        {
            logger.LogError("Failed to seed admin: {Errors}",
                string.Join("; ", result.Errors.Select(e => e.Description)));
            return;
        }

        await userManager.AddToRoleAsync(admin, AppRoles.Admin);
        logger.LogInformation("Seeded admin user '{UserName}'.", userName);
    }

    /// <summary>The starter subjects: code, English name, Arabic name.</summary>
    private static readonly (string Code, string Name, string NameAr)[] StarterSubjects =
    [
        ("MATH", "Mathematics", "الرياضيات"),
        ("AR", "Arabic", "اللغة العربية"),
        ("EN", "English", "اللغة الإنجليزية"),
        ("SCI", "Science", "العلوم"),
        ("PHY", "Physics", "الفيزياء"),
        ("CHEM", "Chemistry", "الكيمياء"),
        ("BIO", "Biology", "الأحياء")
    ];

    /// <summary>
    /// Adds the starter subjects to an empty table. On an existing database, gives the starter
    /// subjects their Arabic name when they have none yet (databases seeded before NameAr existed).
    /// </summary>
    private static async Task SeedSubjectsAsync(ApplicationDbContext db)
    {
        if (!await db.Subjects.AnyAsync())
        {
            db.Subjects.AddRange(StarterSubjects.Select(s => new Subject { Name = s.Name, NameAr = s.NameAr, Code = s.Code }));
            await db.SaveChangesAsync();
            return;
        }

        var codes = StarterSubjects.Select(s => s.Code).ToList();
        var missing = await db.Subjects.Where(s => s.NameAr == null && codes.Contains(s.Code)).ToListAsync();
        var taken = (await db.Subjects.Where(s => s.NameAr != null).Select(s => s.NameAr!).ToListAsync()).ToHashSet();

        foreach (var subject in missing)
        {
            var arabic = StarterSubjects.First(s => s.Code == subject.Code).NameAr;
            if (taken.Add(arabic))
            {
                subject.NameAr = arabic;
            }
        }

        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Fills <see cref="ApplicationUser.SearchName"/> for accounts created before the column
    /// existed; new and renamed accounts get it from the FullName setter.
    /// </summary>
    private static async Task FillSearchNamesAsync(ApplicationDbContext db)
    {
        var users = await db.Users.Where(u => u.SearchName == "" && u.FullName != "").ToListAsync();
        foreach (var user in users)
        {
            user.FullName = user.FullName;
        }

        if (users.Count > 0)
        {
            await db.SaveChangesAsync();
        }
    }
}
