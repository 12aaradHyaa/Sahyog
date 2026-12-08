using Microsoft.EntityFrameworkCore;
using Sahyog.Api.Infrastructure.Data;

namespace Sahyog.Api.Tests.Unit;

/// <summary>
/// Checks the "dates are UTC" setting in AppDbContext by looking at the EF Core model.
/// Building the model does not open a database connection.
/// </summary>
public class UtcDateTimeTests
{
    private static AppDbContext CreateContext() =>
        new(new DbContextOptionsBuilder<AppDbContext>().UseSqlServer("Server=unused;Database=unused").Options);

    [Fact]
    public void Every_DateTime_column_including_nullable_ones_is_read_back_as_UTC()
    {
        using var db = CreateContext();
        var dateProperties = db.Model.GetEntityTypes()
            .SelectMany(e => e.GetProperties())
            .Where(p => p.ClrType == typeof(DateTime) || p.ClrType == typeof(DateTime?))
            .ToList();

        // CreatedAt/UpdatedAt/ChangedAt and the nullable HandedOverAt are all covered
        Assert.Contains(dateProperties, p => p.Name == "HandedOverAt" && p.ClrType == typeof(DateTime?));
        foreach (var property in dateProperties)
        {
            var converter = property.GetValueConverter();
            Assert.NotNull(converter);
            // The column type stays the same, so no migration is needed
            Assert.Equal("datetime2", property.GetColumnType());

            // Reading: same clock value, only marked as UTC
            var fromDatabase = new DateTime(2026, 12, 8, 12, 55, 2, DateTimeKind.Unspecified);
            var read = (DateTime)converter.ConvertFromProvider(fromDatabase)!;
            Assert.Equal(DateTimeKind.Utc, read.Kind);
            Assert.Equal(fromDatabase.Ticks, read.Ticks);

            // Saving: the value goes to SQL Server unchanged
            var toSave = new DateTime(2026, 12, 8, 12, 55, 2, DateTimeKind.Utc);
            Assert.Equal(toSave, (DateTime)converter.ConvertToProvider(toSave)!);
        }
    }

    [Fact]
    public void Identity_lockout_time_is_not_touched()
    {
        // LockoutEnd is a DateTimeOffset (it already carries its own offset), so the setting does not apply
        using var db = CreateContext();
        var lockoutEnd = db.Model.GetEntityTypes().SelectMany(e => e.GetProperties()).Single(p => p.Name == "LockoutEnd");
        Assert.Null(lockoutEnd.GetValueConverter());
    }
}
