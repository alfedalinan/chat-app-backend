using ChatApp.Application.Common.Exceptions;
using ChatApp.Application.Common.Interfaces;
using ChatApp.Application.Conversations.DTOs;
using ChatApp.Application.Conversations.Interfaces;
using ChatApp.Domain.Messages;
using MediatR;

namespace ChatApp.Application.Conversations.Commands.SendMessage;

public class SendMessageCommandHandler : IRequestHandler<SendMessageCommand, SendMessageResult>
{
    private readonly IConversationRepository _conversationRepository;
    private readonly ICurrentUserService _currentUserService;

    public SendMessageCommandHandler(
        IConversationRepository conversationRepository,
        ICurrentUserService currentUserService)
    {
        _conversationRepository = conversationRepository;
        _currentUserService = currentUserService;
    }

    public async Task<SendMessageResult> Handle(SendMessageCommand request, CancellationToken cancellationToken)
    {
        var currentUserId = _currentUserService.UserId;
        if (!currentUserId.HasValue)
        {
            throw new UnauthorizedException("User is not authenticated.", "UNAUTHORIZED");
        }

        var conversation = await _conversationRepository.GetByIdAsync(request.ConversationId, cancellationToken);
        if (conversation == null)
        {
            throw new NotFoundException($"Conversation with ID '{request.ConversationId}' was not found.", "CONVERSATION_NOT_FOUND");
        }

        var isParticipant = conversation.Participants.Any(p => p.UserId == currentUserId.Value);
        if (!isParticipant)
        {
            throw new NotFoundException($"Conversation with ID '{request.ConversationId}' was not found.", "CONVERSATION_NOT_FOUND");
        }

        var idempotencyKey = request.IdempotencyKey.Trim();
        var existingMessage = await _conversationRepository.GetMessageBySenderAndIdempotencyKeyAsync(currentUserId.Value, idempotencyKey, cancellationToken);
        if (existingMessage != null)
        {
            EnsureMatchingMessage(existingMessage, request.ConversationId, request.Content);
            return new SendMessageResult(ToDto(existingMessage), WasCreated: false);
        }

        var message = new Message(conversation.Id, currentUserId.Value, request.Content, idempotencyKey);
        conversation.Touch();

        await _conversationRepository.AddMessageAsync(message, cancellationToken);

        try
        {
            await _conversationRepository.SaveChangesAsync(cancellationToken);
        }
        catch (MessageIdempotencyConflictException)
        {
            var winningMessage = await _conversationRepository.GetMessageBySenderAndIdempotencyKeyAsync(currentUserId.Value, idempotencyKey, cancellationToken);
            if (winningMessage is null)
            {
                throw;
            }

            EnsureMatchingMessage(winningMessage, request.ConversationId, request.Content);
            return new SendMessageResult(ToDto(winningMessage), WasCreated: false);
        }

        return new SendMessageResult(ToDto(message), WasCreated: true);
    }

    private static void EnsureMatchingMessage(Message message, Guid conversationId, string content)
    {
        if (message.ConversationId != conversationId || message.Content != content)
        {
            throw new ConflictException("Idempotency key already used with a different conversation or payload.", "IDEMPOTENCY_CONFLICT");
        }
    }

    private static MessageDto ToDto(Message message) => new(message.Id, message.ConversationId, message.SenderId, message.Content, message.CreatedAt);
}
