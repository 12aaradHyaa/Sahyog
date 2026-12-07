namespace Sahyog.Api.Features.ReferenceData;

// Response shapes for the dropdown lists (states, districts, categories).
public record StateDto(int Id, string Name);
public record DistrictDto(int Id, string Name);
public record CategoryDto(int Id, string Name, string Icon);
