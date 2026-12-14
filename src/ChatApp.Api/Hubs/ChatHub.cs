using ChatApp.Application.Conversations.Commands.SendMessage;
using ChatApp.Application.Conversations.DTOs;
using ChatApp.Application.Conversations.Interfaces;
using ChatApp.Application.Common.Identity;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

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

    public async Task<MessageDto> SendMessage(Guid conversationId, string content, string idempotencyKey)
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

        // Resolve participants after persistence and route by authenticated user identity.
        // This delivers to every active connection for each participant, without requiring
        // clients to join a conversation group.
        try
        {
            var conversation = await _conversationRepository.GetByIdAsync(conversationId);
            if (conversation is null)
            {
                return messageDto;
            }

            foreach (var participant in conversation.Participants.Select(p => p.UserId).Distinct())
            {
                try
                {
                    await Clients.User(participant.ToString()).SendAsync("MessageReceived", messageDto);
                }
                catch (Exception deliveryEx)
                {
                    _logger.LogWarning(
                        deliveryEx,
                        "SignalR message delivery failed. Event={Event} Operation={Operation} ConnectionId={ConnectionId} UserId={UserId} RecipientUserId={RecipientUserId} ConversationId={ConversationId} MessageId={MessageId}",
                        "MessageDeliveryFailed",
                        "SendMessage",
                        Context.ConnectionId,
                        userId,
                        participant,
                        conversationId,
                        messageDto.Id);
                }
            }
        }
        catch (Exception participantResolutionEx)
        {
            _logger.LogWarning(
                participantResolutionEx,
                "SignalR message recipients could not be resolved. Event={Event} Operation={Operation} ConnectionId={ConnectionId} UserId={UserId} ConversationId={ConversationId} MessageId={MessageId}",
                "MessageRecipientsResolutionFailed",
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
