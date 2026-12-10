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
// AddDbContext registers AppDbContext as "scoped": one instance per HTTP request.
// EnableRetryOnFailure retries short network/database hiccups automatically. Because of it,
// a hand-written transaction must run inside an "execution strategy" (see SehatService.PublishAsync).
builder.Services.AddDbContext<AppDbContext>(o =>
    o.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure(maxRetryCount: 5)));

// ---------- Identity (accounts + password hashing) ----------
// AddIdentityCore (not AddIdentity): we want Identity's user store, password hashing, lockout
// and roles, but not its cookie login. Login is done with JWT tokens instead (below), which
// suits a separate Angular app calling a JSON API.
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
// Every call with "Authorization: Bearer <token>" has its token checked here: signature (made with
// our secret key), issuer, audience and expiry. If all pass, the user id and roles inside the token
// become HttpContext.User. Nothing is looked up in the database at this step; CurrentUser does that.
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
// Services ask for a TimeProvider instead of calling DateTime.UtcNow directly. The real app gets the
// system clock; tests can control time, which matters for the 14-day expiry and 7-day confirmation rules.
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

// In development the Angular dev server forwards /api calls (proxy.conf.json); localhost:4200 is
// also allowed here in case the browser calls the API directly.
// In Docker the web container (nginx) serves the app and forwards /api from the same address,
// so no CORS origins are needed there (the list stays empty).
var corsOrigins = config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(o => o.AddDefaultPolicy(p =>
    p.WithOrigins(corsOrigins).AllowAnyHeader().AllowAnyMethod()));

// Who is the visitor? The login rate limit is counted per visitor IP address. In Docker every call
// arrives from nginx, so nginx (frontend/nginx.conf) puts the real visitor IP in X-Forwarded-For.
// The API believes that header ONLY when the call comes from a private network address: Docker's
// internal network (where nginx is) or this computer (127.0.0.1 / ::1). A header sent from any other
// address is ignored, so nobody on the internet can pretend to be someone else to avoid the limit.
// ForwardLimit = 1 (the default) means only the last address in the header is used: the one nginx wrote.
builder.Services.Configure<ForwardedHeadersOptions>(o =>
{
    o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
    o.KnownIPNetworks.Clear();
    o.KnownProxies.Clear();
    o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("10.0.0.0/8"));      // private networks,
    o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("172.16.0.0/12"));   // including the ones
    o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("192.168.0.0/16"));  // Docker creates
    o.KnownIPNetworks.Add(System.Net.IPNetwork.Parse("127.0.0.0/8"));     // this computer (IPv4)
    o.KnownProxies.Add(System.Net.IPAddress.IPv6Loopback);                // this computer (IPv6)
});

// ---------- Application services ----------
// "Scoped" = one instance per HTTP request. Our services use AppDbContext (also scoped), so they
// must be scoped too. The background worker is a singleton, so it creates its own scope each run.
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
    // Only applies migrations automatically when explicitly enabled (docker-compose.yml turns it on,
    // because the database in the container starts empty).
    // Locally, migrations are reviewed and applied by hand (see docs/database.md).
    if (config.GetValue("Database:ApplyMigrationsOnStartup", false))
        await db.Database.MigrateAsync();
    await scope.ServiceProvider.GetRequiredService<DataSeeder>().SeedAsync();
}

// ---------- HTTP pipeline ----------
// Middleware runs in this order for every request. Order matters: errors are caught first,
// the rate limiter runs before login checks, and authentication (who are you?) must come
// before authorization (are you allowed?).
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

// Simple liveness check: confirms the API is running and can reach the database
// (useful after "docker compose up": open http://localhost:8080/api/ping).
app.MapGet("/api/ping", async (AppDbContext db, CancellationToken ct) =>
    Results.Ok(new { status = "ok", database = await db.Database.CanConnectAsync(ct) ? "ok" : "unreachable" }));

app.Run();

// The code above has no visible class (top-level statements), but the compiler creates one named
// Program. Declaring it here makes it public, so the integration tests can start the whole API
// in memory with WebApplicationFactory<Program> (see Sahyog.Api.Tests/Integration/SahyogApiFactory.cs).
public partial class Program;
