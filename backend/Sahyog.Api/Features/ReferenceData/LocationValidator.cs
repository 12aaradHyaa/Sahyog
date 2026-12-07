using Microsoft.EntityFrameworkCore;
using Sahyog.Api.Domain;
using Sahyog.Api.Infrastructure.Data;

namespace Sahyog.Api.Features.ReferenceData;

/// <summary>Shared checks for location fields used by registration, profile and listings.</summary>
public class LocationValidator(AppDbContext db)
{
    public async Task EnsureValidAsync(int stateId, int districtId, CancellationToken ct)
    {
        // The district must exist and belong to the chosen state
        var ok = await db.Districts.AnyAsync(d => d.Id == districtId && d.StateId == stateId, ct);
        if (!ok) throw new BusinessRuleException("Please choose your state and district from the list.");
    }
}
