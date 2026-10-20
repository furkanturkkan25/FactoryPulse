using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using FactoryPulse.Infrastructure.Auth;
using FactoryPulse.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;

namespace FactoryPulse.Api.Auth;

public sealed record LoginRequest(string Username, string Password);
public sealed record LoginResponse(string Token, string Username, string Role, DateTime ExpiresAt);

public static class AuthEndpoints
{
    public static WebApplication MapAuthEndpoints(this WebApplication app)
    {
        app.MapPost("/api/auth/login", async (
            LoginRequest request, FactoryPulseDbContext db, IConfiguration config) =>
        {
            var user = await db.Users.FirstOrDefaultAsync(u => u.Username == request.Username);
            if (user is null || !user.IsActive || !PasswordHasher.Verify(request.Password, user.PasswordHash))
            {
                return Results.Unauthorized();
            }

            var expires = DateTime.UtcNow.AddHours(8);
            var claims = new[]
            {
                new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
                new Claim(ClaimTypes.Name, user.Username),
                new Claim(ClaimTypes.Role, user.Role),
            };

            var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(
                config["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key is not configured.")));
            var token = new JwtSecurityToken(
                issuer: config["Jwt:Issuer"],
                audience: config["Jwt:Audience"],
                claims: claims,
                expires: expires,
                signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));

            return Results.Ok(new LoginResponse(
                new JwtSecurityTokenHandler().WriteToken(token), user.Username, user.Role, expires));
        });

        app.MapGet("/api/auth/me", (ClaimsPrincipal user) => Results.Ok(new
        {
            username = user.Identity?.Name,
            role = user.FindFirstValue(ClaimTypes.Role),
            isAuthenticated = user.Identity?.IsAuthenticated ?? false,
        })).RequireAuthorization();

        return app;
    }
}
