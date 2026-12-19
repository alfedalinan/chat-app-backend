using ChatApp.Api.Configuration;
using FluentAssertions;
using Microsoft.Extensions.Configuration;

namespace ChatApp.Api.IntegrationTests.Configuration;

public class ProductionConfigurationValidatorTests
{
    [Fact]
    public void Validate_ShouldAcceptValidPostgreSqlAndUtf8JwtSecret()
    {
        var configuration = BuildConfiguration(
            "Host=localhost;Database=chatapp;Username=postgres;Password=development",
            "秘密秘密秘密秘密秘密秘密秘密秘密");

        var action = () => ProductionConfigurationValidator.Validate(configuration);

        action.Should().NotThrow();
    }

    [Fact]
    public void Validate_ShouldRejectMissingConnectionStringWithoutEchoingValues()
    {
        var configuration = BuildConfiguration(null, "a-valid-secret-that-is-at-least-32-bytes");

        var exception = Assert.Throws<InvalidOperationException>(
            () => ProductionConfigurationValidator.Validate(configuration));

        exception.Message.Should().Contain("ConnectionStrings:DefaultConnection");
        exception.Message.Should().NotContain("a-valid-secret");
    }

    [Fact]
    public void Validate_ShouldRejectMalformedConnectionStringWithoutEchoingValues()
    {
        var configuration = BuildConfiguration("not a postgres connection string", "a-valid-secret-that-is-at-least-32-bytes");

        var exception = Assert.Throws<InvalidOperationException>(
            () => ProductionConfigurationValidator.Validate(configuration));

        exception.Message.Should().Contain("ConnectionStrings:DefaultConnection");
        exception.Message.Should().NotContain("not a postgres connection string");
    }

    [Fact]
    public void Validate_ShouldMeasureJwtSecretInUtf8Bytes()
    {
        var configuration = BuildConfiguration(
            "Host=localhost;Database=chatapp;Username=postgres;Password=development",
            "秘密秘密秘密秘密秘密秘密");

        var action = () => ProductionConfigurationValidator.Validate(configuration);

        action.Should().NotThrow();
    }

    [Fact]
    public void Validate_ShouldRejectTooShortJwtSecretWithoutEchoingValue()
    {
        const string secret = "short-secret";
        var configuration = BuildConfiguration(
            "Host=localhost;Database=chatapp;Username=postgres;Password=development",
            secret);

        var exception = Assert.Throws<InvalidOperationException>(
            () => ProductionConfigurationValidator.Validate(configuration));

        exception.Message.Should().Contain("JwtSettings:Secret");
        exception.Message.Should().NotContain(secret);
    }

    private static IConfiguration BuildConfiguration(string? connectionString, string? secret)
    {
        var values = new Dictionary<string, string?>
        {
            ["ConnectionStrings:DefaultConnection"] = connectionString,
            ["JwtSettings:Secret"] = secret
        };

        return new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .Build();
    }
}
