using System.Net;
using System.Net.Http.Json;
using ChatApp.Application.Users.Commands.LoginUser;
using ChatApp.Application.Users.Commands.RegisterUser;
using ChatApp.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ChatApp.Api.IntegrationTests.Controllers;

public class UsersControllerIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public UsersControllerIntegrationTests(WebApplicationFactory<Program> factory)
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
                    options.UseInMemoryDatabase("InMemoryDbForUsersSearchTesting");
                });
            });
        });
    }

    [Fact]
    public async Task Search_ShouldReturn401Unauthorized_WhenNotAuthenticated()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/users/search?q=test");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Search_ShouldReturnMatchingUsersAndExcludeSelf_WhenAuthenticatedAndQueryIsValid()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var user1Username = $"user1_{uniqueSuffix}";
        var user2Username = $"user2_{uniqueSuffix}";
        var password = "Password123!";

        // Register User 1 and login
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user1Username, $"{user1Username}@example.com", password));
        
        // Register User 2
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user2Username, $"{user2Username}@example.com", password));

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(user1Username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        // Search for the unique suffix matching both users
        var response = await client.GetAsync($"/api/users/search?q={uniqueSuffix}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadFromJsonAsync<SearchResponseWrapper>();
        content.Should().NotBeNull();
        content!.Success.Should().BeTrue();
        content.Data.Should().Contain(u => u.Username == user2Username);
        content.Data.Should().NotContain(u => u.Username == user1Username);
    }

    [Fact]
    public async Task Search_ShouldReturn400BadRequest_WhenQueryIsMissing()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var username = $"searchable2_{uniqueSuffix}";
        var email = $"searchable2_{uniqueSuffix}@example.com";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(username, email, password));
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        var response = await client.GetAsync("/api/users/search");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private class LoginResponseWrapper
    {
        public bool Success { get; set; }
        public LoginData Data { get; set; } = default!;
    }

    private class LoginData
    {
        public string Token { get; set; } = default!;
    }

    private class SearchResponseWrapper
    {
        public bool Success { get; set; }
        public List<UserSearchResultDto> Data { get; set; } = default!;
    }

    private class UserSearchResultDto
    {
        public Guid Id { get; set; }
        public string Username { get; set; } = default!;
        public string Email { get; set; } = default!;
    }
}
