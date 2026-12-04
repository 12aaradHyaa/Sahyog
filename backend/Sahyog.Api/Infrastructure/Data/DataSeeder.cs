using System.Text.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Sahyog.Api.Domain;

namespace Sahyog.Api.Infrastructure.Data;

public class SeedOptions
{
    public const string Section = "Seed";

    /// <summary>First admin account, created only if no user with this phone exists. Leave empty to skip.</summary>
    public string? AdminPhone { get; set; }
    public string? AdminPassword { get; set; }
    public string AdminName { get; set; } = "Sahyog Admin";
}

/// <summary>
/// Fills in reference data on startup. It only ever INSERTS rows that are missing;
/// it never updates or deletes existing data, so it is safe to run every time.
/// </summary>
public class DataSeeder(
    AppDbContext db,
    UserManager<AppUser> userManager,
    RoleManager<IdentityRole> roleManager,
    Microsoft.Extensions.Options.IOptions<SeedOptions> seedOptions,
    TimeProvider clock,
    IWebHostEnvironment env,
    ILogger<DataSeeder> logger)
{
    private static readonly (string Name, string Icon)[] DefaultCategories =
    [
        ("Food", "basket"),
        ("Medicines", "capsule"),
        ("Clothes", "bag"),
        ("Blankets and Bedding", "moon-stars"),
        ("Medical Equipment", "heart-pulse"),
        ("Books and Study Material", "book"),
        ("Hygiene and Sanitary Items", "droplet"),
        ("Baby Care", "balloon-heart"),
        ("Household Items", "house"),
        ("Other", "box-seam"),
    ];

    public async Task SeedAsync(CancellationToken ct = default)
    {
        await SeedRolesAsync();
        await SeedLocationsAsync(ct);
        await SeedCategoriesAsync(ct);
        await SeedAdminAsync(ct);
    }

    private async Task SeedRolesAsync()
    {
        foreach (var role in new[] { Roles.Admin, Roles.Member })
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));
    }

    private async Task SeedLocationsAsync(CancellationToken ct)
    {
        if (await db.States.AnyAsync(ct)) return;

        var path = Path.Combine(AppContext.BaseDirectory, "Infrastructure", "Data", "SeedData", "india-locations.json");
        await using var stream = File.OpenRead(path);
        var states = await JsonSerializer.DeserializeAsync<List<LocationSeed>>(stream, JsonSerializerOptions.Web, ct)
                     ?? throw new InvalidOperationException("india-locations.json is empty.");

        db.States.AddRange(states.Select(s => new State
        {
            Name = s.Name,
            Districts = s.Districts.Select(d => new District { Name = d }).ToList(),
        }));
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Seeded {States} states/UTs and {Districts} districts",
            states.Count, states.Sum(s => s.Districts.Count));
    }

    private async Task SeedCategoriesAsync(CancellationToken ct)
    {
        var existing = await db.Categories.Select(c => c.Name).ToListAsync(ct);
        var order = 0;
        foreach (var (name, icon) in DefaultCategories)
        {
            order += 10;
            if (!existing.Contains(name))
                db.Categories.Add(new Category { Name = name, Icon = icon, SortOrder = order });
        }
        await db.SaveChangesAsync(ct);
    }

    private async Task SeedAdminAsync(CancellationToken ct)
    {
        var opts = seedOptions.Value;
        if (string.IsNullOrWhiteSpace(opts.AdminPhone) || string.IsNullOrWhiteSpace(opts.AdminPassword))
        {
            if (!env.IsEnvironment("Testing"))
                logger.LogWarning("No Seed:AdminPhone / Seed:AdminPassword configured, so no admin account was created.");
            return;
        }

        if (!PhoneNumber.TryNormalize(opts.AdminPhone, out var phone))
            throw new InvalidOperationException("Seed:AdminPhone is not a valid Indian mobile number.");

        if (await userManager.FindByNameAsync(phone) is not null) return;

        // The admin needs a home location like every user; use the first district alphabetically.
        var district = await db.Districts.OrderBy(d => d.StateId).ThenBy(d => d.Name).FirstAsync(ct);
        var admin = new AppUser
        {
            UserName = phone,
            PhoneNumber = phone,
            FullName = opts.AdminName,
            AccountType = AccountType.Individual,
            StateId = district.StateId,
            DistrictId = district.Id,
            Area = "Admin",
            PinCode = "000000",
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        var result = await userManager.CreateAsync(admin, opts.AdminPassword);
        if (!result.Succeeded)
            throw new InvalidOperationException("Could not create the admin account: " +
                                                string.Join(" ", result.Errors.Select(e => e.Description)));
        await userManager.AddToRolesAsync(admin, [Roles.Admin, Roles.Member]);
        logger.LogInformation("Created the first admin account");
    }

    private sealed record LocationSeed(string Name, List<string> Districts);
}

public static class Roles
{
    public const string Admin = "Admin";
    public const string Member = "Member";
}
