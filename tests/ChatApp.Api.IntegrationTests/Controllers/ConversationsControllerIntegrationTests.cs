using System.Net;
using System.Net.Http.Json;
using ChatApp.Application.Conversations.Commands.CreatePrivateConversation;
using ChatApp.Application.Users.Commands.LoginUser;
using ChatApp.Application.Users.Commands.RegisterUser;
using ChatApp.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace ChatApp.Api.IntegrationTests.Controllers;

public class ConversationsControllerIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ConversationsControllerIntegrationTests(WebApplicationFactory<Program> factory)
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
                    options.UseInMemoryDatabase("InMemoryDbForConversationsTesting");
                });
            });
        });
    }

    [Fact]
    public async Task CreatePrivate_ShouldReturn401Unauthorized_WhenNotAuthenticated()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync("/api/conversations", new CreatePrivateConversationCommand(Guid.NewGuid()));

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CreatePrivate_ShouldReturn400BadRequest_WhenSelfChatAttempted()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var username = $"user_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(username, $"{username}@example.com", password));
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        var meResponse = await client.GetAsync("/api/auth/me");
        var meResult = await meResponse.Content.ReadFromJsonAsync<MeResponseWrapper>();
        var currentUserId = meResult!.Data.Id;

        var response = await client.PostAsJsonAsync("/api/conversations", new CreatePrivateConversationCommand(currentUserId));
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreatePrivate_ShouldReturn404NotFound_WhenTargetUserDoesNotExist()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var username = $"user_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(username, $"{username}@example.com", password));
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        var nonExistentId = Guid.NewGuid();
        var response = await client.PostAsJsonAsync("/api/conversations", new CreatePrivateConversationCommand(nonExistentId));
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task CreatePrivate_ShouldCreateNewConversationAndReturn201OrReturnExisting200()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var user1Username = $"user1_{uniqueSuffix}";
        var user2Username = $"user2_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user1Username, $"{user1Username}@example.com", password));
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user2Username, $"{user2Username}@example.com", password));

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(user1Username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        // Get user 2 ID via search
        var searchResponse = await client.GetAsync($"/api/users/search?q={user2Username}");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SearchResponseWrapper>();
        var user2Id = searchResult!.Data.First(u => u.Username == user2Username).Id;

        // First call: Should create new conversation -> 201 Created
        var response1 = await client.PostAsJsonAsync("/api/conversations", new CreatePrivateConversationCommand(user2Id));
        response1.StatusCode.Should().Be(HttpStatusCode.Created);

        var convResult1 = await response1.Content.ReadFromJsonAsync<ConversationResponseWrapper>();
        convResult1.Should().NotBeNull();
        convResult1!.Success.Should().BeTrue();
        convResult1.Data.Participants.Should().HaveCount(2);

        // Second call: Should return existing conversation -> 200 OK
        var response2 = await client.PostAsJsonAsync("/api/conversations", new CreatePrivateConversationCommand(user2Id));
        response2.StatusCode.Should().Be(HttpStatusCode.OK);

        var convResult2 = await response2.Content.ReadFromJsonAsync<ConversationResponseWrapper>();
        convResult2.Should().NotBeNull();
        convResult2!.Success.Should().BeTrue();
        convResult2.Data.Id.Should().Be(convResult1.Data.Id);
    }

    [Fact]
    public async Task GetMyConversations_ShouldReturn401Unauthorized_WhenNotAuthenticated()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync("/api/conversations");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetMyConversations_ShouldReturnConversationsList_WhenAuthenticated()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var user1Username = $"user1_{uniqueSuffix}";
        var user2Username = $"user2_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user1Username, $"{user1Username}@example.com", password));
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user2Username, $"{user2Username}@example.com", password));

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(user1Username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        var searchResponse = await client.GetAsync($"/api/users/search?q={user2Username}");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SearchResponseWrapper>();
        var user2Id = searchResult!.Data.First(u => u.Username == user2Username).Id;

        await client.PostAsJsonAsync("/api/conversations", new CreatePrivateConversationCommand(user2Id));

        var response = await client.GetAsync("/api/conversations");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var listWrapper = await response.Content.ReadFromJsonAsync<ConversationListResponseWrapper>();
        listWrapper.Should().NotBeNull();
        listWrapper!.Success.Should().BeTrue();
        listWrapper.Data.Should().HaveCount(1);
        listWrapper.Data[0].Participants.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetConversationById_ShouldReturn401Unauthorized_WhenNotAuthenticated()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync($"/api/conversations/{Guid.NewGuid()}");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetConversationById_ShouldReturn200OK_WithConversationDetails_WhenAuthenticatedParticipant()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var user1Username = $"user1_{uniqueSuffix}";
        var user2Username = $"user2_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user1Username, $"{user1Username}@example.com", password));
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user2Username, $"{user2Username}@example.com", password));

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(user1Username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        var searchResponse = await client.GetAsync($"/api/users/search?q={user2Username}");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SearchResponseWrapper>();
        var user2Id = searchResult!.Data.First(u => u.Username == user2Username).Id;

        var createResponse = await client.PostAsJsonAsync("/api/conversations", new CreatePrivateConversationCommand(user2Id));
        var convResult = await createResponse.Content.ReadFromJsonAsync<ConversationResponseWrapper>();
        var conversationId = convResult!.Data.Id;

        var response = await client.GetAsync($"/api/conversations/{conversationId}");
        response.StatusCode.Should().Be(HttpStatusCode.OK);

        var getResult = await response.Content.ReadFromJsonAsync<ConversationResponseWrapper>();
        getResult.Should().NotBeNull();
        getResult!.Success.Should().BeTrue();
        getResult.Data.Id.Should().Be(conversationId);
        getResult.Data.Participants.Should().HaveCount(2);
    }

    [Fact]
    public async Task GetConversationById_ShouldReturn404NotFound_WhenAuthenticatedNonMember()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var user1Username = $"user1_{uniqueSuffix}";
        var user2Username = $"user2_{uniqueSuffix}";
        var user3Username = $"user3_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user1Username, $"{user1Username}@example.com", password));
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user2Username, $"{user2Username}@example.com", password));
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user3Username, $"{user3Username}@example.com", password));

        // User 1 & User 2 create a conversation
        var loginResponse1 = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(user1Username, password));
        var loginResult1 = await loginResponse1.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult1!.Data.Token);

        var searchResponse = await client.GetAsync($"/api/users/search?q={user2Username}");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SearchResponseWrapper>();
        var user2Id = searchResult!.Data.First(u => u.Username == user2Username).Id;

        var createResponse = await client.PostAsJsonAsync("/api/conversations", new CreatePrivateConversationCommand(user2Id));
        var convResult = await createResponse.Content.ReadFromJsonAsync<ConversationResponseWrapper>();
        var conversationId = convResult!.Data.Id;

        // User 3 logs in and tries to access conversation between User 1 and User 2
        var loginResponse3 = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(user3Username, password));
        var loginResult3 = await loginResponse3.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult3!.Data.Token);

        var response = await client.GetAsync($"/api/conversations/{conversationId}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetConversationById_ShouldReturn404NotFound_WhenConversationDoesNotExist()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var username = $"user_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(username, $"{username}@example.com", password));
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        var nonExistentId = Guid.NewGuid();
        var response = await client.GetAsync($"/api/conversations/{nonExistentId}");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SendMessage_ShouldReturn401Unauthorized_WhenNotAuthenticated()
    {
        var client = _factory.CreateClient();
        var response = await client.PostAsJsonAsync($"/api/conversations/{Guid.NewGuid()}/messages", new { Content = "Hello" });

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SendMessage_ShouldReturn400BadRequest_WhenContentIsEmptyOrOverLimit()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var username = $"user_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(username, $"{username}@example.com", password));
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        var response = await client.PostAsJsonAsync($"/api/conversations/{Guid.NewGuid()}/messages", new { Content = "" });
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var validationError = await response.Content.ReadFromJsonAsync<ErrorResponseWrapper>();
        validationError!.Success.Should().BeFalse();
        validationError.Error.Code.Should().Be("VALIDATION_ERROR");

        var whitespaceResponse = await client.PostAsJsonAsync($"/api/conversations/{Guid.NewGuid()}/messages", new { Content = "   " });
        whitespaceResponse.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        var whitespaceError = await whitespaceResponse.Content.ReadFromJsonAsync<ErrorResponseWrapper>();
        whitespaceError!.Error.Code.Should().Be("VALIDATION_ERROR");

        var overLimitContent = new string('a', 10001);
        var responseOverLimit = await client.PostAsJsonAsync($"/api/conversations/{Guid.NewGuid()}/messages", new { Content = overLimitContent });
        responseOverLimit.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SendMessage_ShouldReturnCreatedMessageAttributedToAuthenticatedUser_WhenIdempotencyKeyIsOmitted()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var user1Username = $"sender_{uniqueSuffix}";
        var user2Username = $"recipient_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user1Username, $"{user1Username}@example.com", password));
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user2Username, $"{user2Username}@example.com", password));

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(user1Username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        var recipientSearch = await client.GetAsync($"/api/users/search?q={user2Username}");
        var recipient = (await recipientSearch.Content.ReadFromJsonAsync<SearchResponseWrapper>())!.Data.Single(u => u.Username == user2Username);

        var createResponse = await client.PostAsJsonAsync("/api/conversations", new CreatePrivateConversationCommand(recipient.Id));
        var conversation = (await createResponse.Content.ReadFromJsonAsync<ConversationResponseWrapper>())!.Data;
        var sender = conversation.Participants.Single(p => p.Username == user1Username);

        var response = await client.PostAsJsonAsync($"/api/conversations/{conversation.Id}/messages", new { Content = "Hello from the authenticated sender" });

        response.StatusCode.Should().Be(HttpStatusCode.Created);
        var result = await response.Content.ReadFromJsonAsync<MessageResponseWrapper>();
        result!.Success.Should().BeTrue();
        result.Data.ConversationId.Should().Be(conversation.Id);
        result.Data.SenderId.Should().Be(sender.UserId);
        result.Data.Content.Should().Be("Hello from the authenticated sender");
    }

    [Fact]
    public async Task SendMessage_ShouldReturn404NotFound_WhenConversationNotFoundOrNonMember()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var user1Username = $"user1_{uniqueSuffix}";
        var user2Username = $"user2_{uniqueSuffix}";
        var user3Username = $"user3_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user1Username, $"{user1Username}@example.com", password));
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user2Username, $"{user2Username}@example.com", password));
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user3Username, $"{user3Username}@example.com", password));

        // User 1 & User 2 conversation
        var loginResponse1 = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(user1Username, password));
        var loginResult1 = await loginResponse1.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult1!.Data.Token);

        var searchResponse = await client.GetAsync($"/api/users/search?q={user2Username}");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SearchResponseWrapper>();
        var user2Id = searchResult!.Data.First(u => u.Username == user2Username).Id;

        var createResponse = await client.PostAsJsonAsync("/api/conversations", new CreatePrivateConversationCommand(user2Id));
        var convResult = await createResponse.Content.ReadFromJsonAsync<ConversationResponseWrapper>();
        var conversationId = convResult!.Data.Id;

        // User 3 tries to send message
        var loginResponse3 = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(user3Username, password));
        var loginResult3 = await loginResponse3.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult3!.Data.Token);

        var response = await client.PostAsJsonAsync($"/api/conversations/{conversationId}/messages", new { Content = "Hello" });
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SendMessage_ShouldReturnOriginalMessage_WhenIdempotencyKeyReusedWithSamePayload()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var user1Username = $"user1_{uniqueSuffix}";
        var user2Username = $"user2_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user1Username, $"{user1Username}@example.com", password));
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user2Username, $"{user2Username}@example.com", password));

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(user1Username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        var searchResponse = await client.GetAsync($"/api/users/search?q={user2Username}");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SearchResponseWrapper>();
        var user2Id = searchResult!.Data.First(u => u.Username == user2Username).Id;

        var createResponse = await client.PostAsJsonAsync("/api/conversations", new CreatePrivateConversationCommand(user2Id));
        var convResult = await createResponse.Content.ReadFromJsonAsync<ConversationResponseWrapper>();
        var conversationId = convResult!.Data.Id;

        var idempotencyKey = Guid.NewGuid().ToString();
        var requestMessage = new { Content = "Idempotent message content" };

        // First send: should succeed with 201 Created
        var request1 = new HttpRequestMessage(HttpMethod.Post, $"/api/conversations/{conversationId}/messages")
        {
            Content = JsonContent.Create(requestMessage)
        };
        request1.Headers.Add("Idempotency-Key", idempotencyKey);

        var response1 = await client.SendAsync(request1);
        response1.StatusCode.Should().Be(HttpStatusCode.Created);
        var msg1 = await response1.Content.ReadFromJsonAsync<MessageResponseWrapper>();

        // Second send with same key and payload: should return original message (201 or 200 - our handler returns 201 Created or 200 OK depending on message status, or 201 created status code in controller). Let's check response status code.
        var request2 = new HttpRequestMessage(HttpMethod.Post, $"/api/conversations/{conversationId}/messages")
        {
            Content = JsonContent.Create(requestMessage)
        };
        request2.Headers.Add("Idempotency-Key", idempotencyKey);

        var response2 = await client.SendAsync(request2);
        response2.StatusCode.Should().Be(HttpStatusCode.Created);
        var msg2 = await response2.Content.ReadFromJsonAsync<MessageResponseWrapper>();

        msg2!.Data.Id.Should().Be(msg1!.Data.Id);
    }

    [Fact]
    public async Task SendMessage_ShouldReturnConflict_WhenIdempotencyKeyReusedWithDifferentPayload()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var user1Username = $"user1_{uniqueSuffix}";
        var user2Username = $"user2_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user1Username, $"{user1Username}@example.com", password));
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user2Username, $"{user2Username}@example.com", password));

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(user1Username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        var searchResponse = await client.GetAsync($"/api/users/search?q={user2Username}");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SearchResponseWrapper>();
        var user2Id = searchResult!.Data.First(u => u.Username == user2Username).Id;

        var createResponse = await client.PostAsJsonAsync("/api/conversations", new CreatePrivateConversationCommand(user2Id));
        var convResult = await createResponse.Content.ReadFromJsonAsync<ConversationResponseWrapper>();
        var conversationId = convResult!.Data.Id;

        var idempotencyKey = Guid.NewGuid().ToString();

        // First send
        var request1 = new HttpRequestMessage(HttpMethod.Post, $"/api/conversations/{conversationId}/messages")
        {
            Content = JsonContent.Create(new { Content = "Original content" })
        };
        request1.Headers.Add("Idempotency-Key", idempotencyKey);
        var response1 = await client.SendAsync(request1);
        response1.StatusCode.Should().Be(HttpStatusCode.Created);

        // Second send with same key but different content
        var request2 = new HttpRequestMessage(HttpMethod.Post, $"/api/conversations/{conversationId}/messages")
        {
            Content = JsonContent.Create(new { Content = "Different content" })
        };
        request2.Headers.Add("Idempotency-Key", idempotencyKey);
        var response2 = await client.SendAsync(request2);
        response2.StatusCode.Should().Be(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task GetConversationMessages_ShouldReturn401Unauthorized_WhenNotAuthenticated()
    {
        var client = _factory.CreateClient();
        var response = await client.GetAsync($"/api/conversations/{Guid.NewGuid()}/messages");

        response.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task GetConversationMessages_ShouldReturn400BadRequest_WhenPageSizeOrCursorInvalid()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var username = $"user_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(username, $"{username}@example.com", password));
        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        var responseInvalidSize = await client.GetAsync($"/api/conversations/{Guid.NewGuid()}/messages?pageSize=0");
        responseInvalidSize.StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var responseInvalidCursor = await client.GetAsync($"/api/conversations/{Guid.NewGuid()}/messages?cursor=invalid_base64_or_format");
        responseInvalidCursor.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task GetConversationMessages_ShouldReturn404NotFound_WhenConversationNotFoundOrNonMember()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var user1Username = $"user1_{uniqueSuffix}";
        var user2Username = $"user2_{uniqueSuffix}";
        var user3Username = $"user3_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user1Username, $"{user1Username}@example.com", password));
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user2Username, $"{user2Username}@example.com", password));
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user3Username, $"{user3Username}@example.com", password));

        var loginResponse1 = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(user1Username, password));
        var loginResult1 = await loginResponse1.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult1!.Data.Token);

        var searchResponse = await client.GetAsync($"/api/users/search?q={user2Username}");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SearchResponseWrapper>();
        var user2Id = searchResult!.Data.First(u => u.Username == user2Username).Id;

        var createResponse = await client.PostAsJsonAsync("/api/conversations", new CreatePrivateConversationCommand(user2Id));
        var convResult = await createResponse.Content.ReadFromJsonAsync<ConversationResponseWrapper>();
        var conversationId = convResult!.Data.Id;

        // User 3 tries to get messages
        var loginResponse3 = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(user3Username, password));
        var loginResult3 = await loginResponse3.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult3!.Data.Token);

        var response = await client.GetAsync($"/api/conversations/{conversationId}/messages");
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetConversationMessages_ShouldReturnPagedMessagesInChronologicalOrderWithPagination()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var user1Username = $"user1_{uniqueSuffix}";
        var user2Username = $"user2_{uniqueSuffix}";
        var password = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user1Username, $"{user1Username}@example.com", password));
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(user2Username, $"{user2Username}@example.com", password));

        var loginResponse = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(user1Username, password));
        var loginResult = await loginResponse.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", loginResult!.Data.Token);

        var searchResponse = await client.GetAsync($"/api/users/search?q={user2Username}");
        var searchResult = await searchResponse.Content.ReadFromJsonAsync<SearchResponseWrapper>();
        var user2Id = searchResult!.Data.First(u => u.Username == user2Username).Id;

        var createResponse = await client.PostAsJsonAsync("/api/conversations", new CreatePrivateConversationCommand(user2Id));
        var convResult = await createResponse.Content.ReadFromJsonAsync<ConversationResponseWrapper>();
        var conversationId = convResult!.Data.Id;

        // Send 3 messages
        await client.PostAsJsonAsync($"/api/conversations/{conversationId}/messages", new { Content = "Message 1" });
        await client.PostAsJsonAsync($"/api/conversations/{conversationId}/messages", new { Content = "Message 2" });
        await client.PostAsJsonAsync($"/api/conversations/{conversationId}/messages", new { Content = "Message 3" });

        // Request page size 2
        var page1Response = await client.GetAsync($"/api/conversations/{conversationId}/messages?pageSize=2");
        page1Response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page1Result = await page1Response.Content.ReadFromJsonAsync<PagedMessagesResponseWrapper>();

        page1Result.Should().NotBeNull();
        page1Result!.Success.Should().BeTrue();
        page1Result.Data.Messages.Should().HaveCount(2);
        // Chronological order for the newest 2 messages: Message 2 then Message 3
        page1Result.Data.Messages[0].Content.Should().Be("Message 2");
        page1Result.Data.Messages[1].Content.Should().Be("Message 3");
        page1Result.Data.NextCursor.Should().NotBeNull();

        // Request next page with cursor (getting older messages)
        var page2Response = await client.GetAsync($"/api/conversations/{conversationId}/messages?pageSize=2&cursor={Uri.EscapeDataString(page1Result.Data.NextCursor!)}");
        page2Response.StatusCode.Should().Be(HttpStatusCode.OK);
        var page2Result = await page2Response.Content.ReadFromJsonAsync<PagedMessagesResponseWrapper>();

        page2Result.Should().NotBeNull();
        page2Result!.Success.Should().BeTrue();
        page2Result.Data.Messages.Should().HaveCount(1);
        page2Result.Data.Messages[0].Content.Should().Be("Message 1");
        page2Result.Data.NextCursor.Should().BeNull();
    }

    private class PagedMessagesResponseWrapper
    {
        public bool Success { get; set; }
        public PagedMessagesData Data { get; set; } = default!;
    }

    private class PagedMessagesData
    {
        public List<MessageDto> Messages { get; set; } = default!;
        public string? NextCursor { get; set; }
    }

    private class MessageResponseWrapper
    {
        public bool Success { get; set; }
        public MessageDto Data { get; set; } = default!;
    }

    private class ErrorResponseWrapper
    {
        public bool Success { get; set; }
        public ErrorData Error { get; set; } = default!;
    }

    private class ErrorData
    {
        public string Code { get; set; } = default!;
    }

    private class MessageDto
    {
        public Guid Id { get; set; }
        public Guid ConversationId { get; set; }
        public Guid SenderId { get; set; }
        public string Content { get; set; } = default!;
        public DateTimeOffset CreatedAt { get; set; }
    }

    private class ConversationListResponseWrapper
    {
        public bool Success { get; set; }
        public List<ConversationDto> Data { get; set; } = default!;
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

    private class MeResponseWrapper
    {
        public bool Success { get; set; }
        public UserDto Data { get; set; } = default!;
    }

    private class UserDto
    {
        public Guid Id { get; set; }
    }

    private class ConversationResponseWrapper
    {
        public bool Success { get; set; }
        public ConversationDto Data { get; set; } = default!;
    }

    private class ConversationDto
    {
        public Guid Id { get; set; }
        public bool IsGroup { get; set; }
        public List<ParticipantDto> Participants { get; set; } = default!;
    }

    private class ParticipantDto
    {
        public Guid UserId { get; set; }
        public string Username { get; set; } = default!;
    }
}
