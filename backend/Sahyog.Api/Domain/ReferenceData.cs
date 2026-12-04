namespace Sahyog.Api.Domain;

/// <summary>An Indian state or union territory. Seeded from Infrastructure/Data/SeedData/india-locations.json.</summary>
public class State
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public List<District> Districts { get; set; } = [];
}

public class District
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public int StateId { get; set; }
    public State State { get; set; } = null!;
}

/// <summary>Kind of resource, e.g. Food, Medicines. Seeded on startup.</summary>
public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";

    /// <summary>Bootstrap Icons name (without "bi-") so the frontend can show a recognisable picture.</summary>
    public string Icon { get; set; } = "box";

    public int SortOrder { get; set; }
}
