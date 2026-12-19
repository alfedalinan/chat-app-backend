using System.Text;
using Npgsql;

namespace ChatApp.Api.Configuration;

public static class ProductionConfigurationValidator
{
    private const string ConnectionStringKey = "ConnectionStrings:DefaultConnection";
    private const string JwtSecretKey = "JwtSettings:Secret";
    private const int MinimumJwtSecretBytes = 32;

    public static void Validate(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                $"Configuration '{ConnectionStringKey}' is required and must be a valid PostgreSQL connection string.");
        }

        try
        {
            _ = new NpgsqlConnectionStringBuilder(connectionString);
        }
        catch (ArgumentException)
        {
            throw new InvalidOperationException(
                $"Configuration '{ConnectionStringKey}' must be a valid PostgreSQL connection string.");
        }

        var secret = configuration[JwtSecretKey];
        if (string.IsNullOrWhiteSpace(secret))
        {
            throw new InvalidOperationException(
                $"Configuration '{JwtSecretKey}' is required and must be at least {MinimumJwtSecretBytes} UTF-8 bytes.");
        }

        if (Encoding.UTF8.GetByteCount(secret) < MinimumJwtSecretBytes)
        {
            throw new InvalidOperationException(
                $"Configuration '{JwtSecretKey}' must be at least {MinimumJwtSecretBytes} UTF-8 bytes.");
        }

        var settings = new RateLimitSettings();
        configuration.GetSection("RateLimits").Bind(settings);
        ValidateRule("RateLimits:Login", settings.Login);
        ValidateRule("RateLimits:Registration", settings.Registration);
        ValidateRule("RateLimits:Messages", settings.Messages);
    }

    private static void ValidateRule(string key, RateLimitRule rule)
    {
        if (rule.PermitLimit <= 0 || rule.WindowSeconds <= 0)
            throw new InvalidOperationException($"Configuration '{key}' must define positive PermitLimit and WindowSeconds values.");
    }
}
