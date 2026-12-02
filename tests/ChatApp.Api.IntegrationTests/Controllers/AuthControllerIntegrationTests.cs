using System.Net;
using System.Net.Http.Json;
using ChatApp.Application.Users.Commands.RegisterUser;
using ChatApp.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ChatApp.Api.IntegrationTests.Controllers;

public class AuthControllerIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public AuthControllerIntegrationTests(WebApplicationFactory<Program> factory)
    {
        _factory = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureServices(services =>
            {
                var descriptors = services.Where(
                    d => d.ServiceType == typeof(DbContextOptions<AppDbContext>) ||
                         d.ServiceType == typeof(AppDbContext) ||
                         d.ServiceType.Name.Contains("DbContext") ||
                         d.ServiceType.FullName?.Contains("EntityFrameworkCore") == true).ToList();

                foreach (var descriptor in descriptors)
                {
                    services.Remove(descriptor);
                }

                services.AddDbContext<AppDbContext>(options =>
                {
                    options.UseInMemoryDatabase("InMemoryDbForTesting");
                });
            });
        });
    }

    [Fact]
    public async Task Register_ShouldReturn201Created_WhenRequestIsValid()
    {
        var client = _factory.CreateClient();
        var command = new RegisterUserCommand("newuser", "newuser@example.com", "Password123!");

        var response = await client.PostAsJsonAsync("/api/auth/register", command);
        if (response.StatusCode != HttpStatusCode.Created)
        {
            var err = await response.Content.ReadAsStringAsync();
            throw new Exception($"Failed with status {response.StatusCode}: {err}");
        }

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        
        var content = await response.Content.ReadFromJsonAsync<JsonElementWrapper>();
        content.Should().NotBeNull();
        content!.Success.Should().BeTrue();
    }

    [Fact]
    public async Task Register_ShouldReturn400BadRequest_WhenValidationFails()
    {
        var client = _factory.CreateClient();
        var command = new RegisterUserCommand("ab", "invalid-email", "123");

        var response = await client.PostAsJsonAsync("/api/auth/register", command);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        
        var content = await response.Content.ReadFromJsonAsync<ErrorResponseWrapper>();
        content.Should().NotBeNull();
        content!.Success.Should().BeFalse();
        content.Error.Code.Should().Be("VALIDATION_ERROR");
    }

    [Fact]
    public async Task Register_ShouldReturn409Conflict_WhenUsernameOrEmailAlreadyExists()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var command = new RegisterUserCommand($"user_{uniqueSuffix}", $"user_{uniqueSuffix}@example.com", "Password123!");

        var response1 = await client.PostAsJsonAsync("/api/auth/register", command);
        response1.StatusCode.Should().Be(HttpStatusCode.Created);

        var response2 = await client.PostAsJsonAsync("/api/auth/register", command);
        response2.StatusCode.Should().Be(HttpStatusCode.Conflict);

        var content = await response2.Content.ReadFromJsonAsync<ErrorResponseWrapper>();
        content.Should().NotBeNull();
        content!.Success.Should().BeFalse();
        content.Error.Code.Should().Be("USERNAME_TAKEN");
    }

    private class JsonElementWrapper
    {
        public bool Success { get; set; }
    }

    private class ErrorResponseWrapper
    {
        public bool Success { get; set; }
        public ErrorDetail Error { get; set; } = default!;
    }

    private class ErrorDetail
    {
        public string Code { get; set; } = default!;
        public string Message { get; set; } = default!;
    }
}
