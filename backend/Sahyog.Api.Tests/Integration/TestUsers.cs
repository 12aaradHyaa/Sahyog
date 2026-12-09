using System.Net.Http.Json;
using Sahyog.Api.Domain;
using Sahyog.Api.Features.Auth;
using Sahyog.Api.Features.ReferenceData;
using Sahyog.Api.Features.Resources;

namespace Sahyog.Api.Tests.Integration;

/// <summary>Helpers to create accounts and listings through the real API.</summary>
public class TestUsers(SahyogApiFactory factory)
{
    private static int _counter = Random.Shared.Next(0, 9_000_000);

    /// <summary>A unique, valid Indian mobile number for each call.</summary>
    public static string NewPhone() => "7" + Interlocked.Increment(ref _counter).ToString("D9");

    /// <summary>The default test location: Lucknow, Uttar Pradesh (the demo city).</summary>
    public Task<(int StateId, int DistrictId)> AnyLocationAsync() => LocationAsync("Uttar Pradesh", "Lucknow");

    /// <summary>Looks up the ids of a seeded state and district by name.</summary>
    public async Task<(int StateId, int DistrictId)> LocationAsync(string stateName, string districtName)
    {
        var anon = factory.CreateClient();
        var states = await anon.GetFromJsonAsync<List<StateDto>>("/api/states", SahyogApiFactory.Json);
        var state = states!.First(s => s.Name == stateName);
        var districts = await anon.GetFromJsonAsync<List<DistrictDto>>($"/api/states/{state.Id}/districts", SahyogApiFactory.Json);
        return (state.Id, districts!.First(d => d.Name == districtName).Id);
    }

    public async Task<RegisterRequest> RegistrationAsync(AccountType type = AccountType.Individual, string? phone = null)
    {
        var (stateId, districtId) = await AnyLocationAsync();
        return new RegisterRequest
        {
            FullName = type == AccountType.Organisation ? "Org Contact" : "Test Person",
            Phone = phone ?? NewPhone(),
            Password = "password123",
            AccountType = type,
            OrganisationName = type == AccountType.Organisation ? "Helping Hands NGO" : null,
            AddressLine = type == AccountType.Organisation ? "12 Vibhuti Khand" : "Flat 4, Private Lane",
            ShowFullAddress = false,
            StateId = stateId,
            DistrictId = districtId,
            Area = "Gomti Nagar",
            PinCode = "226010",
        };
    }

    public async Task<(HttpClient Client, AuthResponse Auth)> RegisterAsync(AccountType type = AccountType.Individual)
    {
        var res = await factory.CreateClient().PostJsonAsync("/api/auth/register", await RegistrationAsync(type));
        var auth = await res.ReadAsync<AuthResponse>();
        return (factory.CreateClient(auth.Token), auth);
    }

    public async Task<HttpClient> AdminAsync()
    {
        var res = await factory.CreateClient().PostJsonAsync("/api/auth/login",
            new LoginRequest { Phone = SahyogApiFactory.AdminPhone, Password = SahyogApiFactory.AdminPassword });
        return factory.CreateClient((await res.ReadAsync<AuthResponse>()).Token);
    }

    /// <summary>A valid listing form. Without a location it is in Lucknow (Gomti Nagar, 226010).</summary>
    public async Task<SaveResourceRequest> ListingAsync(int quantity = 10, string title = "Rice bags",
        (int StateId, int DistrictId)? location = null, string area = "Gomti Nagar", string pinCode = "226010")
    {
        var (stateId, districtId) = location ?? await AnyLocationAsync();
        var categories = await factory.CreateClient().GetFromJsonAsync<List<CategoryDto>>("/api/categories", SahyogApiFactory.Json);
        return new SaveResourceRequest
        {
            CategoryId = categories!.First(c => c.Name == "Food").Id,
            Title = title,
            Description = "Fresh, unopened 5 kg bags",
            Quantity = quantity,
            Unit = "bags",
            StateId = stateId,
            DistrictId = districtId,
            Area = area,
            PinCode = pinCode,
        };
    }

    public async Task<ResourceDto> CreateListingAsync(HttpClient owner, int quantity = 10, string title = "Rice bags",
        (int StateId, int DistrictId)? location = null, string area = "Gomti Nagar", string pinCode = "226010")
    {
        var res = await owner.PostJsonAsync("/api/resources", await ListingAsync(quantity, title, location, area, pinCode));
        return await res.ReadAsync<ResourceDto>();
    }
}
