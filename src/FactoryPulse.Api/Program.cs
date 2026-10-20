using System.Text;
using FactoryPulse.Api.Auth;
using FactoryPulse.Api.Endpoints;
using FactoryPulse.Api.Hubs;
using FactoryPulse.Infrastructure.Data;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

// Database: SQLite locally (any OS), SQL Server when Database:Provider = "SqlServer"
// and ConnectionStrings:FactoryPulse points at a real server.
var provider = builder.Configuration["Database:Provider"] ?? "Sqlite";
var connectionString = builder.Configuration.GetConnectionString("FactoryPulse")
    ?? DbContextFactory.DefaultSqliteConnectionString();

// Resolve a relative SQLite path against the solution root (folder containing
// FactoryPulse.slnx) so the API and the Collector share one database file
// no matter which folder the API is launched from.
if (!string.Equals(provider, "SqlServer", StringComparison.OrdinalIgnoreCase)
    && connectionString.Contains("Data Source=", StringComparison.OrdinalIgnoreCase))
{
    var rawPath = connectionString.Split("Data Source=", StringSplitOptions.RemoveEmptyEntries)[0]
        .Split(';')[0].Trim();
    if (!Path.IsPathFullyQualified(rawPath))
    {
        var dir = new DirectoryInfo(builder.Environment.ContentRootPath);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "FactoryPulse.slnx")))
        {
            dir = dir.Parent;
        }

        var root = dir?.FullName ?? builder.Environment.ContentRootPath;
        var absolute = Path.GetFullPath(Path.Combine(root, "data", "factorypulse.db"));
        Directory.CreateDirectory(Path.GetDirectoryName(absolute)!);
        connectionString = $"Data Source={absolute}";
    }
}

builder.Services.AddDbContext<FactoryPulseDbContext>(options =>
{
    if (string.Equals(provider, "SqlServer", StringComparison.OrdinalIgnoreCase))
    {
        options.UseSqlServer(connectionString);
    }
    else
    {
        options.UseSqlite(connectionString);
    }
});

builder.Services.AddCors(options =>
    options.AddDefaultPolicy(policy => policy.AllowAnyOrigin().AllowAnyMethod().AllowAnyHeader()));
builder.Services.AddOpenApi();
builder.Services.AddSignalR();
builder.Services.AddHostedService<LiveBroadcastService>();

// JWT auth + role policies (Phase 5)
// Role matrix: Operator = acknowledge alarms, start/stop downtime
//              Engineer = + work orders  |  Admin = + products
builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(options =>
    {
        options.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidateAudience = true,
            ValidateLifetime = true,
            ValidateIssuerSigningKey = true,
            ValidIssuer = builder.Configuration["Jwt:Issuer"],
            ValidAudience = builder.Configuration["Jwt:Audience"],
            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(
                builder.Configuration["Jwt:Key"]
                ?? throw new InvalidOperationException("Jwt:Key is not configured."))),
        };
    });
builder.Services.AddAuthorizationBuilder()
    .AddPolicy("OperatorOrAbove", p => p.RequireRole("Operator", "Engineer", "Admin"))
    .AddPolicy("EngineerOrAdmin", p => p.RequireRole("Engineer", "Admin"))
    .AddPolicy("AdminOnly", p => p.RequireRole("Admin"));

var app = builder.Build();

// Create tables + seed the filling line on first run.
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<FactoryPulseDbContext>();
    await DatabaseSeeder.SeedAsync(db);
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();
app.MapOpenApi(); // /openapi/v1.json
app.MapHub<FactoryHub>("/hubs/factory");
app.MapAuthEndpoints();
app.MapFactoryPulseEndpoints();

app.Run();
