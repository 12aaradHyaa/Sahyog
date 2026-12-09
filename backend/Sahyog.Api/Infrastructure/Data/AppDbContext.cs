using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Sahyog.Api.Domain;

namespace Sahyog.Api.Infrastructure.Data;

/// <summary>
/// The EF Core database context: maps C# classes to SQL Server tables.
/// IdentityDbContext adds the AspNetUsers / AspNetRoles / ... tables used for login.
/// </summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : IdentityDbContext<AppUser>(options)
{
    public DbSet<State> States => Set<State>();
    public DbSet<District> Districts => Set<District>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Resource> Resources => Set<Resource>();
    public DbSet<ResourceRequest> Requests => Set<ResourceRequest>();
    public DbSet<RequestStatusChange> RequestStatusChanges => Set<RequestStatusChange>();
    public DbSet<SehatArticle> SehatArticles => Set<SehatArticle>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Store enums as readable text ("Pending") instead of numbers, so the data is easy to read in SSMS.
        configurationBuilder.Properties<AccountType>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<OrganisationStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<RequestStatus>().HaveConversion<string>().HaveMaxLength(20);
        configurationBuilder.Properties<SehatCategory>().HaveConversion<string>().HaveMaxLength(30);

        // We always save times in UTC, but SQL Server's datetime2 does not remember that, so EF Core
        // reads them back as "unspecified". Mark them as UTC again, so the JSON ends with "Z" and the
        // browser converts them to the user's local time (otherwise India would see times 5.5 hours early).
        // This only changes how values are read; the columns and the stored data stay the same.
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
    }

    /// <summary>Saves a DateTime unchanged and marks it as UTC when it is read from the database.</summary>
    private class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        value => value,
        value => DateTime.SpecifyKind(value, DateTimeKind.Utc));

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<AppUser>(e =>
        {
            e.Property(u => u.FullName).HasMaxLength(100);
            e.Property(u => u.OrganisationName).HasMaxLength(150);
            e.Property(u => u.OrganisationReviewNote).HasMaxLength(500);
            e.Property(u => u.Area).HasMaxLength(100);
            e.Property(u => u.PinCode).HasMaxLength(6).IsFixedLength();
            e.Property(u => u.AddressLine).HasMaxLength(250);
            e.Property(u => u.BlockedReason).HasMaxLength(500);
            e.HasOne(u => u.State).WithMany().HasForeignKey(u => u.StateId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(u => u.District).WithMany().HasForeignKey(u => u.DistrictId).OnDelete(DeleteBehavior.Restrict);
            // One account per phone number (UserName already has a unique index; this covers PhoneNumber too).
            e.HasIndex(u => u.PhoneNumber).IsUnique().HasFilter("[PhoneNumber] IS NOT NULL");
            e.HasIndex(u => u.OrganisationStatus);
        });

        builder.Entity<State>(e =>
        {
            e.Property(s => s.Name).HasMaxLength(100);
            e.HasIndex(s => s.Name).IsUnique();
        });

        builder.Entity<District>(e =>
        {
            e.Property(d => d.Name).HasMaxLength(100);
            e.HasIndex(d => new { d.StateId, d.Name }).IsUnique();
            e.HasOne(d => d.State).WithMany(s => s.Districts).HasForeignKey(d => d.StateId).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Category>(e =>
        {
            e.Property(c => c.Name).HasMaxLength(60);
            e.Property(c => c.Icon).HasMaxLength(40);
            e.HasIndex(c => c.Name).IsUnique();
        });

        builder.Entity<Resource>(e =>
        {
            e.Property(r => r.Title).HasMaxLength(100);
            e.Property(r => r.Description).HasMaxLength(1000);
            e.Property(r => r.Unit).HasMaxLength(30);
            e.Property(r => r.Area).HasMaxLength(100);
            e.Property(r => r.PinCode).HasMaxLength(6).IsFixedLength();
            e.Property(r => r.AddressLine).HasMaxLength(250);
            e.Property(r => r.DeactivationNote).HasMaxLength(500);
            e.Property(r => r.Latitude).HasPrecision(9, 6);
            e.Property(r => r.Longitude).HasPrecision(9, 6);
            e.Property(r => r.RowVersion).IsRowVersion();
            // Last line of defence: even if a bug slipped past Resource.Reserve, SQL Server refuses a negative quantity.
            e.ToTable(t => t.HasCheckConstraint("CK_Resources_QuantityAvailable", "[QuantityAvailable] >= 0"));

            // Foreign keys: a listing belongs to one owner, category, state and district.
            // Restrict = SQL Server refuses to delete a user or category that listings still point to,
            // so nothing disappears by accident (Sahyog closes listings and blocks users instead).
            e.HasOne(r => r.Owner).WithMany().HasForeignKey(r => r.OwnerId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Category).WithMany().HasForeignKey(r => r.CategoryId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.State).WithMany().HasForeignKey(r => r.StateId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.District).WithMany().HasForeignKey(r => r.DistrictId).OnDelete(DeleteBehavior.Restrict);

            // Find Help filters by district/state, newest first.
            e.HasIndex(r => new { r.IsActive, r.DistrictId, r.CreatedAt });
            e.HasIndex(r => new { r.IsActive, r.StateId, r.CreatedAt });
        });

        builder.Entity<ResourceRequest>(e =>
        {
            e.ToTable("Requests", t => t.HasCheckConstraint("CK_Requests_Quantity", "[Quantity] > 0"));
            e.Property(r => r.Message).HasMaxLength(500);
            e.HasOne(r => r.Resource).WithMany().HasForeignKey(r => r.ResourceId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Requester).WithMany().HasForeignKey(r => r.RequesterId).OnDelete(DeleteBehavior.Restrict);
            // History rows belong to their request only, so they are the one thing deleted along with it.
            e.HasMany(r => r.History).WithOne().HasForeignKey(h => h.RequestId).OnDelete(DeleteBehavior.Cascade);

            // Database-level guard: one *open* request per member per listing.
            // Keep the status list in sync with RequestStatusExtensions.IsOpen().
            e.HasIndex(r => new { r.ResourceId, r.RequesterId })
                .IsUnique()
                .HasFilter("[Status] IN ('Pending', 'Approved', 'HandedOver')")
                .HasDatabaseName("UX_Requests_OneOpenPerMemberPerListing");

            e.HasIndex(r => new { r.RequesterId, r.Status });   // My Requests
            e.HasIndex(r => new { r.Status, r.UpdatedAt });     // hourly housekeeping and the admin review list
        });

        builder.Entity<RequestStatusChange>(e =>
        {
            e.ToTable("RequestStatusHistory");
            e.Property(h => h.Note).HasMaxLength(500);
            e.HasOne(h => h.ChangedBy).WithMany().HasForeignKey(h => h.ChangedById).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(h => h.RequestId);
        });

        builder.Entity<SehatArticle>(e =>
        {
            e.Property(a => a.Title).HasMaxLength(SehatArticle.TitleMaxLength);
            e.Property(a => a.Content).HasMaxLength(SehatArticle.ContentMaxLength);
            e.Ignore(a => a.IsDraft);
            e.Ignore(a => a.IsReplaced);

            // Database-level guard: at most one featured article at any time.
            e.HasIndex(a => a.IsFeatured)
                .IsUnique()
                .HasFilter("[IsFeatured] = 1")
                .HasDatabaseName("UX_SehatArticles_OneFeatured");
        });
    }
}
