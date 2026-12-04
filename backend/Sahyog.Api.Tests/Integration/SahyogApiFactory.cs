using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Sahyog.Api.Infrastructure.Data;

namespace Sahyog.Api.Tests.Integration;

/// <summary>
/// Runs the real API in memory against a SEPARATE SQL Server database (Sahyog_Tests by default),
/// which is deleted and re-created at the start of every test run.
/// The developer's "Sahyog" database is never touched: the name is checked below.
///
/// Override the server with the environment variable SAHYOG_TEST_CONNECTION if needed.
/// </summary>
public class SahyogApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    public const string AdminPhone = "9000000099";
    public const string AdminPassword = "AdminPass-123";

    private static readonly string ConnectionString =
        Environment.GetEnvironmentVariable("SAHYOG_TEST_CONNECTION")
        ?? @"Server=.\SQLEXPRESS;Database=Sahyog_Tests;Trusted_Connection=True;TrustServerCertificate=True";

    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Sahyog", ConnectionString);
        builder.UseSetting("Jwt:Key", "integration-tests-only-signing-key-0123456789abcdef");
        builder.UseSetting("Seed:AdminPhone", AdminPhone);
        builder.UseSetting("Seed:AdminPassword", AdminPassword);
        builder.UseSetting("Database:ApplyMigrationsOnStartup", "true");
        builder.UseSetting("BackgroundJobs:Enabled", "false");
        builder.UseSetting("RateLimits:AuthPerMinute", "100000");
    }

    public async Task InitializeAsync()
    {
        var dbName = new SqlConnectionStringBuilder(ConnectionString).InitialCatalog;
        if (!dbName.EndsWith("_Tests", StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"Refusing to reset database '{dbName}': test database names must end with '_Tests'.");

        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(ConnectionString).Options;
        await using (var db = new AppDbContext(options))
            await db.Database.EnsureDeletedAsync();

        _ = Server; // starts the app: applies migrations and seeds reference data + admin
    }

    Task IAsyncLifetime.DisposeAsync() => base.DisposeAsync().AsTask();

    public HttpClient CreateClient(string? token)
    {
        var client = CreateClient();
        if (token is not null) client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}

[CollectionDefinition(Name)]
public class ApiCollection : ICollectionFixture<SahyogApiFactory>
{
    public const string Name = "api";
}

public static class HttpExtensions
{
    public static async Task<T> ReadAsync<T>(this HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        if (!response.IsSuccessStatusCode)
            throw new Xunit.Sdk.XunitException($"Expected success but got {(int)response.StatusCode}: {body}");
        return JsonSerializer.Deserialize<T>(body, SahyogApiFactory.Json)!;
    }

    public static Task<HttpResponseMessage> PostJsonAsync(this HttpClient client, string url, object? body = null) =>
        client.PostAsJsonAsync(url, body ?? new { }, SahyogApiFactory.Json);

    public static Task<HttpResponseMessage> PutJsonAsync(this HttpClient client, string url, object body) =>
        client.PutAsJsonAsync(url, body, SahyogApiFactory.Json);
}
