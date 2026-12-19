using ChatApp.Application.Conversations.Commands.SendMessage;
using ChatApp.Application.Conversations.DTOs;
using ChatApp.Application.Conversations.Interfaces;
using ChatApp.Application.Common.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using ChatApp.Api.Configuration;
using ChatApp.Api.RateLimiting;

namespace ChatApp.Api.Hubs;

[Authorize]
public class ChatHub : Hub
{
    private const int MaxJoinedConversations = 20;
    private const string JoinedConversationsKey = "ChatHub.JoinedConversations";
    private readonly IMediator _mediator;
    private readonly IConversationRepository _conversationRepository;
    private readonly ILogger<ChatHub> _logger;
    private readonly IRateLimitService _rateLimits;
    private readonly RateLimitSettings _rateLimitSettings;

    public ChatHub(
        IMediator mediator,
        IConversationRepository conversationRepository,
        ILogger<ChatHub> logger,
        IRateLimitService rateLimits,
        RateLimitSettings rateLimitSettings)
    {
        _mediator = mediator;
        _conversationRepository = conversationRepository;
        _logger = logger;
        _rateLimits = rateLimits;
        _rateLimitSettings = rateLimitSettings;
    }

    private Guid? GetCurrentUserId() => PrincipalIdentityResolver.ResolveUserId(Context.User);

    public override Task OnConnectedAsync()
    {
        _logger.LogInformation(
            "SignalR hub connection started. Event={Event} ConnectionId={ConnectionId} UserId={UserId}",
            "ConnectionStarted",
            Context.ConnectionId,
            GetCurrentUserId());

        return base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        _logger.LogInformation(
            "SignalR hub connection ended. Event={Event} ConnectionId={ConnectionId} UserId={UserId} DisconnectWithError={DisconnectWithError}",
            "ConnectionEnded",
            Context.ConnectionId,
            GetCurrentUserId(),
            exception is not null);

        Context.Items.Remove(JoinedConversationsKey);
        return base.OnDisconnectedAsync(exception);
    }

    public async Task JoinConversation(Guid conversationId)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            throw new HubException("User is not authenticated.");
        }

        var conversation = await _conversationRepository.GetByIdAsync(conversationId);
        if (conversation == null || !conversation.Participants.Any(p => p.UserId == userId.Value))
        {
            throw new HubException("Conversation not found or user is not a participant.");
        }

        var joinedConversations = GetJoinedConversations();
        if (joinedConversations.Contains(conversationId))
        {
            return;
        }

        if (joinedConversations.Count >= MaxJoinedConversations)
        {
            throw new HubException($"A connection may join at most {MaxJoinedConversations} conversations.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GetGroupName(conversationId));
        joinedConversations.Add(conversationId);
    }

    public async Task LeaveConversation(Guid conversationId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, GetGroupName(conversationId));
        GetJoinedConversations().Remove(conversationId);
    }

    public async Task<MessageDto> SendMessage(Guid conversationId, string content, string idempotencyKey)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            throw new HubException("User is not authenticated.");
        }

        var ip = Context.GetHttpContext()?.Connection.RemoteIpAddress?.ToString() ?? "unknown";
        var decision = _rateLimits.TryAcquire("messages", _rateLimitSettings.Messages,
            [$"user:{userId.Value}", $"ip:{ip}"]);
        if (!decision.Allowed)
            throw new HubException($"Too many messages. Please retry in {decision.RetryAfterSeconds} seconds.");

        SendMessageResult result;
        try
        {
            var command = new SendMessageCommand(conversationId, content, idempotencyKey);
            result = await _mediator.Send(command);
        }
        catch (Exception ex)
        {
            _logger.LogError(
                ex,
                "SignalR message persistence failed. Event={Event} Operation={Operation} ConnectionId={ConnectionId} UserId={UserId} ConversationId={ConversationId}",
                "MessagePersistenceFailed",
                "SendMessage",
                Context.ConnectionId,
                userId,
                conversationId);
            throw new HubException("Unable to send message.");
        }

        if (result.WasCreated)
        {
            try
            {
                await Clients.Group(GetGroupName(conversationId)).SendAsync("MessageReceived", result.Message);
            }
            catch (Exception deliveryEx)
            {
                _logger.LogWarning(
                    deliveryEx,
                    "SignalR message delivery failed. Event={Event} Operation={Operation} ConnectionId={ConnectionId} UserId={UserId} ConversationId={ConversationId} MessageId={MessageId}",
                    "MessageDeliveryFailed",
                    "SendMessage",
                    Context.ConnectionId,
                    userId,
                    conversationId,
                    result.Message.Id);
            }
        }

        return result.Message;
    }

    private HashSet<Guid> GetJoinedConversations()
    {
        if (Context.Items.TryGetValue(JoinedConversationsKey, out var value) && value is HashSet<Guid> joinedConversations)
        {
            return joinedConversations;
        }

        var created = new HashSet<Guid>();
        Context.Items[JoinedConversationsKey] = created;
        return created;
    }

    private static string GetGroupName(Guid conversationId) => "conversation-" + conversationId;
}
