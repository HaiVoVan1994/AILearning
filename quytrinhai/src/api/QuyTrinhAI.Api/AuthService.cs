using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using QuyTrinhAI.Core.Models;
using QuyTrinhAI.Infrastructure.Data;

namespace QuyTrinhAI.Api;

public class AuthService(AppDbContext db)
{
    public async Task<(User? user, string? error)> RegisterAsync(
        string email, string password, string companyName, CancellationToken ct)
    {
        var normalised = email.Trim().ToLowerInvariant();

        if (await db.Users.AnyAsync(u => u.Email == normalised, ct))
            return (null, "Email already registered.");

        var tenant = new Tenant { Name = companyName.Trim() };
        db.Tenants.Add(tenant);

        var user = new User
        {
            TenantId = tenant.Id,
            Email = normalised,
            PasswordHash = HashPassword(password)
        };
        db.Users.Add(user);
        await db.SaveChangesAsync(ct);
        return (user, null);
    }

    public async Task<User?> LoginAsync(string email, string password, CancellationToken ct)
    {
        var normalised = email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == normalised, ct);
        if (user is null) return null;
        return VerifyPassword(password, user.PasswordHash) ? user : null;
    }

    public static string GenerateToken(User user, string secret, string issuer, string audience)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim("tenant_id", user.TenantId.ToString()),
        };
        var token = new JwtSecurityToken(issuer, audience, claims,
            expires: DateTime.UtcNow.AddDays(30),
            signingCredentials: creds);
        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    // PBKDF2-SHA256 with random salt — no extra packages needed
    private static string HashPassword(string password)
    {
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
        return $"{Convert.ToBase64String(salt)}:{Convert.ToBase64String(hash)}";
    }

    private static bool VerifyPassword(string password, string stored)
    {
        var parts = stored.Split(':', 2);
        if (parts.Length != 2) return false;
        var salt = Convert.FromBase64String(parts[0]);
        var expected = Convert.FromBase64String(parts[1]);
        var actual = Rfc2898DeriveBytes.Pbkdf2(password, salt, 100_000, HashAlgorithmName.SHA256, 32);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }
}
