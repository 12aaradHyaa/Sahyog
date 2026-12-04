using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Sahyog.Api.Domain;
using Sahyog.Api.Infrastructure.Data;

namespace Sahyog.Api.Features.Locations;

public record StateDto(int Id, string Name);
public record DistrictDto(int Id, string Name);
public record CategoryDto(int Id, string Name, string Icon);

/// <summary>Reference data for dropdowns: states, districts, categories. Public, cached.</summary>
[ApiController]
[Route("api")]
public class LocationsController(AppDbContext db) : ControllerBase
{
    [HttpGet("states")]
    [OutputCache(Duration = 3600)]
    public async Task<IReadOnlyList<StateDto>> GetStates(CancellationToken ct) =>
        await db.States.OrderBy(s => s.Name).Select(s => new StateDto(s.Id, s.Name)).ToListAsync(ct);

    [HttpGet("states/{stateId:int}/districts")]
    [OutputCache(Duration = 3600)]
    public async Task<IReadOnlyList<DistrictDto>> GetDistricts(int stateId, CancellationToken ct)
    {
        if (!await db.States.AnyAsync(s => s.Id == stateId, ct)) throw new NotFoundException("We could not find that state.");
        return await db.Districts.Where(d => d.StateId == stateId).OrderBy(d => d.Name)
            .Select(d => new DistrictDto(d.Id, d.Name)).ToListAsync(ct);
    }

    [HttpGet("categories")]
    [OutputCache(Duration = 3600)]
    public async Task<IReadOnlyList<CategoryDto>> GetCategories(CancellationToken ct) =>
        await db.Categories.OrderBy(c => c.SortOrder).Select(c => new CategoryDto(c.Id, c.Name, c.Icon)).ToListAsync(ct);
}
