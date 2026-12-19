using System.Net.Http.Json;
using ChatApp.Application.Conversations.Commands.CreatePrivateConversation;
using ChatApp.Application.Conversations.DTOs;
using ChatApp.Application.Users.Commands.LoginUser;
using ChatApp.Application.Users.Commands.RegisterUser;
using ChatApp.Infrastructure.Persistence;
using FluentAssertions;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;
using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Xunit;

namespace ChatApp.Api.IntegrationTests.Hubs;

public class ChatHubIntegrationTests : IClassFixture<WebApplicationFactory<Program>>
{
    private readonly WebApplicationFactory<Program> _factory;

    public ChatHubIntegrationTests(WebApplicationFactory<Program> factory)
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
                    options.UseInMemoryDatabase("InMemoryDbForChatHubTesting");
                });
            });
        });
    }

    [Fact]
    public async Task HubPreflight_ShouldAllowConfiguredOrigin()
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/hubs/chat");
        request.Headers.Add("Origin", "http://localhost:5173");
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type");

        var response = await _factory.CreateClient().SendAsync(request);

        response.IsSuccessStatusCode.Should().BeTrue();
        response.Headers.GetValues("Access-Control-Allow-Origin")
            .Should().ContainSingle("http://localhost:5173");
        response.Headers.GetValues("Access-Control-Allow-Credentials")
            .Should().ContainSingle("true");
    }

    [Fact]
    public async Task HubPreflight_ShouldNotAllowUnconfiguredOrigin()
    {
        using var request = new HttpRequestMessage(HttpMethod.Options, "/hubs/chat");
        request.Headers.Add("Origin", "https://untrusted.example.com");
        request.Headers.Add("Access-Control-Request-Method", "POST");

        var response = await _factory.CreateClient().SendAsync(request);

        response.Headers.Contains("Access-Control-Allow-Origin").Should().BeFalse();
    }

    private async Task<(string Token, Guid UserId, Guid ConversationId)> SetupUserAndConversationAsync(HttpClient client)
    {
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var u1 = $"user1_{uniqueSuffix}";
        var u2 = $"user2_{uniqueSuffix}";
        var pwd = "Password123!";

        var r1 = await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(u1, $"{u1}@example.com", pwd));
        r1.EnsureSuccessStatusCode();
        var r2 = await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(u2, $"{u2}@example.com", pwd));
        r2.EnsureSuccessStatusCode();

        var loginRes = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(u1, pwd));
        loginRes.EnsureSuccessStatusCode();
        var loginData = await loginRes.Content.ReadFromJsonAsync<LoginResponseWrapper>();
        var token = loginData!.Data.Token;

        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token);

        var meRes = await client.GetAsync("/api/auth/me");
        meRes.EnsureSuccessStatusCode();
        var meData = await meRes.Content.ReadFromJsonAsync<MeResponseWrapper>();
        var userId = meData!.Data.Id;

        var searchRes = await client.GetAsync($"/api/users/search?q={u2}");
        searchRes.EnsureSuccessStatusCode();
        var searchData = await searchRes.Content.ReadFromJsonAsync<SearchResponseWrapper>();
        var u2Id = searchData!.Data.First(u => u.Username == u2).Id;

        var convRes = await client.PostAsJsonAsync("/api/conversations", new CreatePrivateConversationCommand(u2Id));
        convRes.EnsureSuccessStatusCode();
        var convData = await convRes.Content.ReadFromJsonAsync<ConversationResponseWrapper>();
        var conversationId = convData!.Data.Id;

        return (token, userId, conversationId);
    }

    [Fact]
    public async Task HubConnection_ShouldFail_WhenNotAuthenticated()
    {
        var client = _factory.CreateClient();
        var hubUrl = _factory.Server.BaseAddress + "hubs/chat";

        var connection = new HubConnectionBuilder()
            .WithUrl(hubUrl, options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
            })
            .Build();

        var act = async () => await connection.StartAsync();
        await act.Should().ThrowAsync<Exception>();
    }

    [Fact]
    public async Task HubConnection_ShouldFail_WhenTokenIsInvalid()
    {
        var invalidToken = "invalid-token-value";
        var connection = CreateHubConnection(invalidToken);

        var act = async () => await connection.StartAsync();

        var exception = await act.Should().ThrowAsync<Exception>();
        exception.Subject.ToString().Should().NotContain(invalidToken);
    }

    [Fact]
    public async Task HubConnection_ShouldFail_WhenTokenIsExpired()
    {
        var client = _factory.CreateClient();
        var (token, _, _) = await SetupUserAndConversationAsync(client);
        var handler = new JwtSecurityTokenHandler();
        var jwt = handler.ReadJwtToken(token);
        var claims = jwt.Claims.Where(claim =>
            claim.Type != JwtRegisteredClaimNames.Exp &&
            claim.Type != JwtRegisteredClaimNames.Nbf &&
            claim.Type != JwtRegisteredClaimNames.Iat);
        var expiredToken = handler.WriteToken(new JwtSecurityToken(
            issuer: jwt.Issuer,
            audience: jwt.Audiences.Single(),
            claims: claims,
            notBefore: DateTime.UtcNow.AddMinutes(-11),
            expires: DateTime.UtcNow.AddMinutes(-10),
            signingCredentials: new SigningCredentials(
                new SymmetricSecurityKey(Encoding.UTF8.GetBytes("SuperSecretKeyWithAtLeast32BytesLengthForSecurity")),
                SecurityAlgorithms.HmacSha256)));

        var connection = CreateHubConnection(expiredToken);
        var act = async () => await connection.StartAsync();

        var exception = await act.Should().ThrowAsync<Exception>();
        exception.Subject.ToString().Should().NotContain(expiredToken);
    }

    [Fact]
    public async Task QueryStringAccessToken_ShouldNotAuthenticateOtherEndpoints()
    {
        var client = _factory.CreateClient();
        var (token, _, _) = await SetupUserAndConversationAsync(client);
        client.DefaultRequestHeaders.Authorization = null;

        var response = await client.GetAsync($"/api/auth/me?access_token={Uri.EscapeDataString(token)}");

        response.StatusCode.Should().Be(System.Net.HttpStatusCode.Unauthorized);
        var body = await response.Content.ReadAsStringAsync();
        body.Should().NotContain(token);
    }

    private HubConnection CreateHubConnection(string token)
    {
        var hubUrl = _factory.Server.BaseAddress + "hubs/chat";
        return new HubConnectionBuilder()
            .WithUrl(hubUrl, options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();
    }

    [Fact]
    public async Task JoinConversation_ShouldSucceed_ForParticipant()
    {
        var client = _factory.CreateClient();
        var (token, _, conversationId) = await SetupUserAndConversationAsync(client);
        var hubUrl = _factory.Server.BaseAddress + "hubs/chat";

        var connection = new HubConnectionBuilder()
            .WithUrl(hubUrl, options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(token);
            })
            .Build();

        await connection.StartAsync();

        var act = async () => await connection.InvokeAsync("JoinConversation", conversationId);
        await act.Should().NotThrowAsync();

        await connection.StopAsync();
    }

    [Fact]
    public async Task DisconnectedClient_ShouldReconnectWithValidToken_AndInvokeAuthorizedMethod()
    {
        var client = _factory.CreateClient();
        var (token, _, conversationId) = await SetupUserAndConversationAsync(client);
        var connection = CreateHubConnection(token);

        try
        {
            await connection.StartAsync();
            await connection.StopAsync();
            connection.State.Should().Be(HubConnectionState.Disconnected);

            await connection.StartAsync();
            await connection.InvokeAsync("JoinConversation", conversationId);
        }
        finally
        {
            await StopConnectionAsync(connection);
        }
    }

    [Fact]
    public async Task JoiningConversationRepeatedly_ShouldDeliverOnlyOneMessagePerConnection()
    {
        var client = _factory.CreateClient();
        var (token, _, conversationId) = await SetupUserAndConversationAsync(client);
        var connection = CreateHubConnection(token);
        var received = new List<MessageDto>();
        var receivedSignal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        try
        {
            await connection.StartAsync();
            await connection.InvokeAsync("JoinConversation", conversationId);
            await connection.InvokeAsync("JoinConversation", conversationId);
            connection.On<MessageDto>("MessageReceived", message =>
            {
                lock (received)
                {
                    received.Add(message);
                    receivedSignal.TrySetResult();
                }
            });

            var sent = await connection.InvokeAsync<MessageDto>(
                "SendMessage", conversationId, "Repeated join message", Guid.NewGuid().ToString("N"));

            await receivedSignal.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await Task.Delay(250);
            lock (received)
            {
                received.Count(message => message.Id == sent.Id).Should().Be(1);
            }
        }
        finally
        {
            await StopConnectionAsync(connection);
        }
    }

    [Fact]
    public async Task JoinConversation_ShouldThrow_ForNonParticipant()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var u1 = $"user1_{uniqueSuffix}";
        var u2 = $"user2_{uniqueSuffix}";
        var u3 = $"user3_{uniqueSuffix}";
        var pwd = "Password123!";

        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(u1, $"{u1}@example.com", pwd));
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(u2, $"{u2}@example.com", pwd));
        await client.PostAsJsonAsync("/api/auth/register", new RegisterUserCommand(u3, $"{u3}@example.com", pwd));

        // Create conv between u1 and u2
        var login1 = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(u1, pwd));
        var data1 = await login1.Content.ReadFromJsonAsync<LoginResponseWrapper>();
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", data1!.Data.Token);

        var search2 = await client.GetAsync($"/api/users/search?q={u2}");
        var search2Data = await search2.Content.ReadFromJsonAsync<SearchResponseWrapper>();
        var u2Id = search2Data!.Data.First(u => u.Username == u2).Id;

        var convRes = await client.PostAsJsonAsync("/api/conversations", new CreatePrivateConversationCommand(u2Id));
        var convData = await convRes.Content.ReadFromJsonAsync<ConversationResponseWrapper>();
        var conversationId = convData!.Data.Id;

        // Login as u3 (non-participant)
        var login3 = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(u3, pwd));
        var data3 = await login3.Content.ReadFromJsonAsync<LoginResponseWrapper>();

        var hubUrl = _factory.Server.BaseAddress + "hubs/chat";
        var connection = new HubConnectionBuilder()
            .WithUrl(hubUrl, options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(data3!.Data.Token);
            })
            .Build();
        var participantConnection = CreateHubConnection(data1!.Data.Token);
        var receivedMessage = new TaskCompletionSource<MessageDto>(TaskCreationOptions.RunContinuationsAsynchronously);

        try
        {
            await participantConnection.StartAsync();
            await participantConnection.InvokeAsync("JoinConversation", conversationId);
            await connection.StartAsync();
            connection.On<MessageDto>("MessageReceived", message => receivedMessage.TrySetResult(message));

            var act = async () => await connection.InvokeAsync("JoinConversation", conversationId);
            await act.Should().ThrowAsync<Exception>();

            await participantConnection.InvokeAsync<MessageDto>(
                "SendMessage", conversationId, "Message for participants only", Guid.NewGuid().ToString("N"));
            await Task.Delay(250);
            receivedMessage.Task.IsCompleted.Should().BeFalse();
        }
        finally
        {
            await StopConnectionAsync(participantConnection);
            await StopConnectionAsync(connection);
        }
    }

    [Fact]
    public async Task SendMessage_ShouldPersistAndBroadcastToGroup_AndReturnAcknowledgement()
    {
        var client = _factory.CreateClient();
        var (token1, _, conversationId) = await SetupUserAndConversationAsync(client);
        var hubUrl = _factory.Server.BaseAddress + "hubs/chat";

        var connection1 = new HubConnectionBuilder()
            .WithUrl(hubUrl, options =>
            {
                options.HttpMessageHandlerFactory = _ => _factory.Server.CreateHandler();
                options.AccessTokenProvider = () => Task.FromResult<string?>(token1);
            })
            .Build();

        await connection1.StartAsync();
        await connection1.InvokeAsync("JoinConversation", conversationId);

        MessageDto? receivedMessage = null;
        connection1.On<MessageDto>("MessageReceived", msg =>
        {
            receivedMessage = msg;
        });

        var ack = await connection1.InvokeAsync<MessageDto>("SendMessage", conversationId, "Hello Realtime SignalR!", "idemp-key-123");

        ack.Should().NotBeNull();
        ack.Id.Should().NotBeEmpty();
        ack.ConversationId.Should().Be(conversationId);
        ack.Content.Should().Be("Hello Realtime SignalR!");

        // Wait briefly for broadcast reception
        for (int i = 0; i < 20 && receivedMessage == null; i++)
        {
            await Task.Delay(50);
        }

        receivedMessage.Should().NotBeNull();
        receivedMessage!.Id.Should().Be(ack.Id);
        receivedMessage.Content.Should().Be("Hello Realtime SignalR!");

        await connection1.StopAsync();
    }

    [Fact]
    public async Task SendMessage_ShouldReject_ForNonParticipant()
    {
        var client = _factory.CreateClient();
        var uniqueSuffix = Guid.NewGuid().ToString("N")[..8];
        var u1 = $"user1_{uniqueSuffix}";
        var u2 = $"user2_{uniqueSuffix}";
        var u3 = $"user3_{uniqueSuffix}";
        var password = "Password123!";

        foreach (var username in new[] { u1, u2, u3 })
        {
            var registration = await client.PostAsJsonAsync(
                "/api/auth/register",
                new RegisterUserCommand(username, $"{username}@example.com", password));
            registration.EnsureSuccessStatusCode();
        }

        var login1 = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(u1, password));
        login1.EnsureSuccessStatusCode();
        var token1 = (await login1.Content.ReadFromJsonAsync<LoginResponseWrapper>())!.Data.Token;
        client.DefaultRequestHeaders.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", token1);

        var search2 = await client.GetAsync($"/api/users/search?q={u2}");
        search2.EnsureSuccessStatusCode();
        var u2Id = (await search2.Content.ReadFromJsonAsync<SearchResponseWrapper>())!.Data
            .First(user => user.Username == u2).Id;
        var conversationResponse = await client.PostAsJsonAsync(
            "/api/conversations",
            new CreatePrivateConversationCommand(u2Id));
        conversationResponse.EnsureSuccessStatusCode();
        var conversationId = (await conversationResponse.Content.ReadFromJsonAsync<ConversationResponseWrapper>())!.Data.Id;

        var login3 = await client.PostAsJsonAsync("/api/auth/login", new LoginUserCommand(u3, password));
        login3.EnsureSuccessStatusCode();
        var token3 = (await login3.Content.ReadFromJsonAsync<LoginResponseWrapper>())!.Data.Token;

        var participantConnection = CreateHubConnection(token1);
        var nonParticipantConnection = CreateHubConnection(token3);
        var unauthorizedContent = $"Unauthorized message {Guid.NewGuid():N}";
        var receivedUnauthorizedMessage = new TaskCompletionSource<MessageDto>(TaskCreationOptions.RunContinuationsAsynchronously);

        try
        {
            await participantConnection.StartAsync();
            await participantConnection.InvokeAsync("JoinConversation", conversationId);
            participantConnection.On<MessageDto>("MessageReceived", message =>
            {
                if (message.Content == unauthorizedContent)
                {
                    receivedUnauthorizedMessage.TrySetResult(message);
                }
            });

            await nonParticipantConnection.StartAsync();

            var act = async () => await nonParticipantConnection.InvokeAsync<MessageDto>(
                "SendMessage", conversationId, unauthorizedContent, Guid.NewGuid().ToString("N"));
            await act.Should().ThrowAsync<Exception>();

            await Task.Delay(250);
            receivedUnauthorizedMessage.Task.IsCompleted.Should().BeFalse();

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            (await db.Messages.AnyAsync(message =>
                message.ConversationId == conversationId && message.Content == unauthorizedContent))
                .Should().BeFalse();
        }
        finally
        {
            await StopConnectionAsync(participantConnection);
            await StopConnectionAsync(nonParticipantConnection);
        }
    }

    [Fact]
    public async Task ConcurrentConnectionsForSameUser_ShouldKeepConnectionScopedGroupsAndIdentity()
    {
        var client = _factory.CreateClient();
        var (token, userId, conversationId) = await SetupUserAndConversationAsync(client);
        var connection1 = CreateHubConnection(token);
        var connection2 = CreateHubConnection(token);
        var firstMessageByConnection1 = new TaskCompletionSource<MessageDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondMessageByConnection1 = new TaskCompletionSource<MessageDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstMessageByConnection2 = new TaskCompletionSource<MessageDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondMessageByConnection2 = new TaskCompletionSource<MessageDto>(TaskCreationOptions.RunContinuationsAsynchronously);
        var receivedMessageIdsByConnection = new Dictionary<string, List<Guid>>();

        try
        {
            await connection1.StartAsync();
            await connection2.StartAsync();

            connection1.ConnectionId.Should().NotBeNullOrWhiteSpace();
            connection2.ConnectionId.Should().NotBeNullOrWhiteSpace();
            connection1.ConnectionId.Should().NotBe(connection2.ConnectionId);

            connection1.On<MessageDto>("MessageReceived", message =>
            {
                lock (receivedMessageIdsByConnection)
                {
                    if (!receivedMessageIdsByConnection.TryGetValue("connection1", out var ids))
                    {
                        ids = new List<Guid>();
                        receivedMessageIdsByConnection["connection1"] = ids;
                    }
                    ids.Add(message.Id);
                }
                if (message.Content == "Message from first connection")
                {
                    firstMessageByConnection1.TrySetResult(message);
                }
                else if (message.Content == "Message from second connection")
                {
                    secondMessageByConnection1.TrySetResult(message);
                }
            });
            connection2.On<MessageDto>("MessageReceived", message =>
            {
                lock (receivedMessageIdsByConnection)
                {
                    if (!receivedMessageIdsByConnection.TryGetValue("connection2", out var ids))
                    {
                        ids = new List<Guid>();
                        receivedMessageIdsByConnection["connection2"] = ids;
                    }
                    ids.Add(message.Id);
                }
                if (message.Content == "Message from first connection")
                {
                    firstMessageByConnection2.TrySetResult(message);
                }
                else if (message.Content == "Message from second connection")
                {
                    secondMessageByConnection2.TrySetResult(message);
                }
            });

            await connection1.InvokeAsync("JoinConversation", conversationId);
            await connection2.InvokeAsync("JoinConversation", conversationId);

            var firstMessage = await connection1.InvokeAsync<MessageDto>(
                "SendMessage", conversationId, "Message from first connection", Guid.NewGuid().ToString("N"));
            var secondMessage = await connection2.InvokeAsync<MessageDto>(
                "SendMessage", conversationId, "Message from second connection", Guid.NewGuid().ToString("N"));

            (await firstMessageByConnection1.Task.WaitAsync(TimeSpan.FromSeconds(5))).Id.Should().Be(firstMessage.Id);
            (await firstMessageByConnection2.Task.WaitAsync(TimeSpan.FromSeconds(5))).Id.Should().Be(firstMessage.Id);
            (await secondMessageByConnection1.Task.WaitAsync(TimeSpan.FromSeconds(5))).Id.Should().Be(secondMessage.Id);
            (await secondMessageByConnection2.Task.WaitAsync(TimeSpan.FromSeconds(5))).Id.Should().Be(secondMessage.Id);
            await Task.Delay(250);
            lock (receivedMessageIdsByConnection)
            {
                receivedMessageIdsByConnection["connection1"].Count(id => id == firstMessage.Id).Should().Be(1);
                receivedMessageIdsByConnection["connection1"].Count(id => id == secondMessage.Id).Should().Be(1);
                receivedMessageIdsByConnection["connection2"].Count(id => id == firstMessage.Id).Should().Be(1);
                receivedMessageIdsByConnection["connection2"].Count(id => id == secondMessage.Id).Should().Be(1);
            }
            firstMessage.SenderId.Should().Be(userId);
            secondMessage.SenderId.Should().Be(userId);
        }
        finally
        {
            await StopConnectionAsync(connection1);
            await StopConnectionAsync(connection2);
        }
    }

    [Fact]
    public async Task DisconnectingOneConnection_ShouldNotAffectTheRemainingConnection()
    {
        var client = _factory.CreateClient();
        var (token, _, conversationId) = await SetupUserAndConversationAsync(client);
        var connection1 = CreateHubConnection(token);
        var connection2 = CreateHubConnection(token);
        var receivedByRemainingConnection = new TaskCompletionSource<MessageDto>(TaskCreationOptions.RunContinuationsAsynchronously);

        try
        {
            await connection1.StartAsync();
            await connection2.StartAsync();
            await connection1.InvokeAsync("JoinConversation", conversationId);
            await connection2.InvokeAsync("JoinConversation", conversationId);

            await connection1.StopAsync();

            connection2.On<MessageDto>("MessageReceived", message => receivedByRemainingConnection.TrySetResult(message));
            var message = await connection2.InvokeAsync<MessageDto>(
                "SendMessage", conversationId, "Message after the other connection stopped", Guid.NewGuid().ToString("N"));

            (await receivedByRemainingConnection.Task.WaitAsync(TimeSpan.FromSeconds(5))).Id.Should().Be(message.Id);
        }
        finally
        {
            await StopConnectionAsync(connection1);
            await StopConnectionAsync(connection2);
        }
    }

    private static async Task StopConnectionAsync(HubConnection connection)
    {
        if (connection.State != HubConnectionState.Disconnected)
        {
            await connection.StopAsync();
        }

        await connection.DisposeAsync();
    }
}

public class LoginResponseWrapper
{
    public bool Success { get; set; }
    public LoginData Data { get; set; } = default!;
}

public class LoginData
{
    public string Token { get; set; } = default!;
}

public class SearchResponseWrapper
{
    public bool Success { get; set; }
    public List<UserSearchResultDto> Data { get; set; } = default!;
}

public class UserSearchResultDto
{
    public Guid Id { get; set; }
    public string Username { get; set; } = default!;
    public string Email { get; set; } = default!;
}

public class MeResponseWrapper
{
    public bool Success { get; set; }
    public UserDto Data { get; set; } = default!;
}

public class UserDto
{
    public Guid Id { get; set; }
}

public class ConversationResponseWrapper
{
    public bool Success { get; set; }
    public ConversationDto Data { get; set; } = default!;
}
