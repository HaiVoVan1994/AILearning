using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Npgsql;

namespace QuyTrinhAI.Infrastructure.Data;

// Used by EF Core design-time tools (dotnet ef migrations add / update)
public class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        var connectionString = ResolveConnectionString();

        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseNpgsql(connectionString);

        return new AppDbContext(optionsBuilder.Options);
    }

    private static string ResolveConnectionString()
    {
        var dir = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (dir != null)
        {
            var envFile = Path.Combine(dir.FullName, ".env.local");
            if (File.Exists(envFile))
            {
                foreach (var line in File.ReadAllLines(envFile))
                {
                    var trimmed = line.Trim();
                    if (trimmed.StartsWith('#') || !trimmed.Contains('=')) continue;
                    var idx = trimmed.IndexOf('=');
                    var key = trimmed[..idx].Trim();
                    var val = trimmed[(idx + 1)..].Trim().Trim('"');
                    if (!string.IsNullOrEmpty(key))
                        Environment.SetEnvironmentVariable(key, val);
                }
                break;
            }
            dir = dir.Parent;
        }

        var raw = Environment.GetEnvironmentVariable("DATABASE_URL")
            ?? "Host=localhost;Port=5433;Database=quytrinhai;Username=postgres;Password=postgres";

        return ParsePostgresUri(raw);
    }

    private static string ParsePostgresUri(string value)
    {
        if (!value.StartsWith("postgresql://") && !value.StartsWith("postgres://"))
            return value;

        var uri = new Uri(value);
        var userInfo = uri.UserInfo.Split(':', 2);
        var username = Uri.UnescapeDataString(userInfo[0]);
        var password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : "";
        var database = uri.AbsolutePath.TrimStart('/');
        var port = uri.Port > 0 ? uri.Port : 5432;

        return $"Host={uri.Host};Port={port};Database={database};Username={username};Password={password}";
    }
}
