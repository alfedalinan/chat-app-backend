using ChatApp.Application.Conversations.Commands.SendMessage;
using ChatApp.Application.Conversations.DTOs;
using ChatApp.Application.Conversations.Interfaces;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using System.Security.Claims;

namespace ChatApp.Api.Hubs;

[Authorize]
public class ChatHub : Hub
{
    private readonly IMediator _mediator;
    private readonly IConversationRepository _conversationRepository;
    private readonly ILogger<ChatHub> _logger;

    public ChatHub(
        IMediator mediator,
        IConversationRepository conversationRepository,
        ILogger<ChatHub> logger)
    {
        _mediator = mediator;
        _conversationRepository = conversationRepository;
        _logger = logger;
    }

    private Guid? GetCurrentUserId()
    {
        var userIdClaim = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value
                       ?? Context.User?.FindFirst("sub")?.Value;
        if (Guid.TryParse(userIdClaim, out var userId))
        {
            return userId;
        }
        return null;
    }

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
            exception,
            "SignalR hub connection ended. Event={Event} ConnectionId={ConnectionId} UserId={UserId}",
            "ConnectionEnded",
            Context.ConnectionId,
            GetCurrentUserId());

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

        await Groups.AddToGroupAsync(Context.ConnectionId, GetGroupName(conversationId));
    }

    public async Task LeaveConversation(Guid conversationId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, GetGroupName(conversationId));
    }

    public async Task<MessageDto> SendMessage(Guid conversationId, string content, string? idempotencyKey = null)
    {
        var userId = GetCurrentUserId();
        if (!userId.HasValue)
        {
            throw new HubException("User is not authenticated.");
        }

        MessageDto messageDto;
        try
        {
            var command = new SendMessageCommand(conversationId, content, idempotencyKey);
            messageDto = await _mediator.Send(command);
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

        try
        {
            await Clients.Group(GetGroupName(conversationId)).SendAsync("MessageReceived", messageDto);
        }
        catch (Exception broadcastEx)
        {
            _logger.LogWarning(
                broadcastEx,
                "SignalR message broadcast failed. Event={Event} Operation={Operation} ConnectionId={ConnectionId} UserId={UserId} ConversationId={ConversationId} MessageId={MessageId}",
                "MessageBroadcastFailed",
                "SendMessage",
                Context.ConnectionId,
                userId,
                conversationId,
                messageDto.Id);
        }

        return messageDto;
    }

    private static string GetGroupName(Guid conversationId) => "conversation-" + conversationId;
}
