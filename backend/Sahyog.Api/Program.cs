using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Scalar.AspNetCore;
using Sahyog.Api.Common;
using Sahyog.Api.Domain;
using Sahyog.Api.Features.Admin;
using Sahyog.Api.Features.Auth;
using Sahyog.Api.Features.ReferenceData;
using Sahyog.Api.Features.Requests;
using Sahyog.Api.Features.Resources;
using Sahyog.Api.Features.Sehat;
using Sahyog.Api.Infrastructure.Auth;
using Sahyog.Api.Infrastructure.BackgroundJobs;
using Sahyog.Api.Infrastructure.Data;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

// ---------- Database ----------
var connectionString = config.GetConnectionString("Sahyog")
    ?? throw new InvalidOperationException("Connection string 'ConnectionStrings:Sahyog' is missing.");
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(maxRetryCount: 5)));

// ---------- Identity (accounts + password hashing) ----------
builder.Services
    .AddIdentityCore<AppUser>(o =>
    {
        // Simple but safe password rule: at least 8 characters, no confusing symbol rules.
        o.Password.RequiredLength = 8;
        o.Password.RequireDigit = false;
        o.Password.RequireLowercase = false;
        o.Password.RequireUppercase = false;
        o.Password.RequireNonAlphanumeric = false;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
        o.User.RequireUniqueEmail = false; // email is optional; uniqueness checked in AuthService
        o.User.AllowedUserNameCharacters = "+0123456789"; // user name = phone number
    })
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<AppDbContext>()
    .AddSignInManager();

// ---------- JWT authentication ----------
builder.Services.Configure<JwtOptions>(config.GetSection(JwtOptions.Section));
var jwt = config.GetSection(JwtOptions.Section).Get<JwtOptions>() ?? new JwtOptions();
if (jwt.Key.Length < 32)
    throw new InvalidOperationException("Jwt:Key must be set to a secret of at least 32 characters (see README).");

builder.Services
    .AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(o =>
    {
        o.MapInboundClaims = false; // keep short claim names ("sub", "role")
        o.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwt.Issuer,
            ValidateAudience = true,
            ValidAudience = jwt.Audience,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = jwt.SigningKey,
            ValidateLifetime = true,
            ClockSkew = TimeSpan.FromMinutes(1),
            NameClaimType = TokenClaims.Name,
            RoleClaimType = TokenClaims.Role,
        };
    });
builder.Services.AddAuthorization();

// ---------- API plumbing ----------
builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddOpenApi();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ApiExceptionHandler>();
builder.Services.AddOutputCache();
builder.Services.AddHttpContextAccessor();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy(RateLimitPolicies.Auth, ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            // 100 per minute: high enough for many people on one shared Wi-Fi, low enough to slow down password guessing
            PermitLimit = config.GetValue("RateLimits:AuthPerMinute", 100),
            Window = TimeSpan.FromMinutes(1),
        }));
});

// In development the Angular dev server (localhost:4200) calls the API directly.
// In production both are served from one address through the web container, so CORS is not needed.
var corsOrigins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod()));

// Behind the Docker reverse proxy: trust X-Forwarded-For / -Proto so client IPs (rate limiting) are right.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
});

// ---------- Application services ----------
builder.Services.Configure<SeedOptions>(config.GetSection(SeedOptions.Section));
builder.Services.AddScoped<DataSeeder>();
builder.Services.AddScoped<JwtTokenService>();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddScoped<LocationValidator>();
builder.Services.AddScoped<AuthService>();
builder.Services.AddScoped<ResourceService>();
builder.Services.AddScoped<RequestService>();
builder.Services.AddScoped<AdminService>();
builder.Services.AddScoped<SehatService>();
builder.Services.AddScoped<RequestHousekeeping>();
if (config.GetValue("BackgroundJobs:Enabled", true))
    builder.Services.AddHostedService<RequestHousekeepingWorker>();

var app = builder.Build();

// ---------- Startup: database ----------
await using (var scope = app.Services.CreateAsyncScope())
{
    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    // Only applies migrations automatically when explicitly enabled (Docker/production).
    // Locally, migrations are reviewed and applied by hand (see docs/database.md).
    if (config.GetValue("Database:ApplyMigrationsOnStartup", false))
        await db.Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<DataSeeder>().SeedAsync();
}

// ---------- HTTP pipeline ----------
app.UseForwardedHeaders();
app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();                 // /openapi/v1.json
    app.MapScalarApiReference();      // /scalar  (interactive API explorer)
}

app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.UseOutputCache();

app.MapControllers();

// Simple liveness check used by Docker and to confirm the API can reach the database.
app.MapGet("/api/ping", async (AppDbContext db, CancellationToken ct) =>
    Results.Ok(new { status = "ok", database = await db.Database.CanConnectAsync(ct) ? "ok" : "unreachable" }));

app.Run();

public partial class Program;
