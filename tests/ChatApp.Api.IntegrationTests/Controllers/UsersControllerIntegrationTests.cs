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

        // Search for the unique suffix matching both usernames
        var response = await client.GetAsync($"/api/users/search?q={uniqueSuffix}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadFromJsonAsync<SearchResponseWrapper>();
        content.Should().NotBeNull();
        content!.Success.Should().BeTrue();
        content.Data.Should().Contain(u => u.Username == user2Username);
        content.Data.Should().NotContain(u => u.Username == user1Username);
        var json = await response.Content.ReadAsStringAsync();
        json.Should().NotContain("CreatedAt");
        json.Should().NotContain("Email");
        json.Should().NotContain("Password");
        json.Should().NotContain("PasswordHash");
    }

    [Fact]
    public async Task Search_ShouldNotMatchEmailOnly()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var username = $"searchable_{uniqueSuffix}";
        var email = $"emailonly_{uniqueSuffix}@example.com";
        const string password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(username, email, password));
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        var response = await client.GetAsync($"/api/users/search?q={Uri.EscapeDataString(email.Split('@')[0])}");

        response.StatusCode.Should().Be(HttpStatusCode.OK);
        var content = await response.Content.ReadFromJsonAsync<SearchResponseWrapper>();
        content!.Data.Should().NotContain(u => u.Username == username);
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

    [Fact]
    public async Task Search_ShouldReturn400BadRequest_WhenLimitExceedsMax()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var username = $"searchable3_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(username, $"{username}@example.com", password));
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        var response = await client.GetAsync($"/api/users/search?q=test&limit=101");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task Search_ShouldReturn400BadRequest_WhenOffsetIsNegative()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var username = $"searchable4_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(username, $"{username}@example.com", password));
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        var response = await client.GetAsync($"/api/users/search?q=test&offset=-1");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetById_ShouldReturn401Unauthorized_WhenNotAuthenticated()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync($"/api/users/{Guid.NewGuid()}");
        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetById_ShouldReturn200OkWithUserDetails_WhenUserExists()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var username = $"user1_{uniqueSuffix}";
        var peerUsername = $"peer_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(username, $"{username}@example.com", password));
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(peerUsername, $"{peerUsername}@example.com", password));

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        // Get peer id via search
        var searchResponse = await client.GetAsync($"/api/users/search?q={peerUsername}");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SearchResponseWrapper>();
        var peerId = searchResult!.Data.First(u => u.Username == peerUsername).Id;

        var response = await client.GetAsync($"/api/users/{peerId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var content = await response.Content.ReadFromJsonAsync<UserByIdResponseWrapper>();
        content.Should().NotBeNull();
        content!.Success.Should().BeTrue();
        content.Data.Id.Should().Be(peerId);
        content.Data.Username.Should().Be(peerUsername);
    }

    [Fact]
    public async Task GetById_ShouldReturn404NotFound_WhenUserDoesNotExist()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var username = $"user1_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(username, $"{username}@example.com", password));
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        var nonExistentId = Guid.NewGuid();
        var response = await client.GetAsync($"/api/users/{nonExistentId}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetById_ShouldReturn400BadRequest_WhenAttemptingToSelectSelf()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var username = $"user1_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(username, $"{username}@example.com", password));
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        // Get current user id via /api/auth/me
        var meResponse = await client.GetAsync("/api/auth/me");
        var meResult = await meResponse.Content.ReadFromJsonAsync<MeResponseWrapper>();
        var currentUserId = meResult!.Data.Id;

        var response = await client.GetAsync($"/api/users/{currentUserId}");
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
    }

    private class MeResponseWrapper
    {
        public bool Success { get; set; }
        public UserDto Data { get; set; } = default!;
    }

    private class UserByIdResponseWrapper
    {
        public bool Success { get; set; }
        public UserDto Data { get; set; } = default!;
    }

    private class UserDto
    {
        public Guid Id { get; set; }
        public string Username { get; set; } = default!;
        public string Email { get; set; } = default!;
        public DateTimeOffset CreatedAt { get; set; }
    }
}
