using ChatApp.Application.Common.Exceptions;
using ChatApp.Application.Common.Interfaces;
using ChatApp.Application.Conversations.DTOs;
using ChatApp.Application.Conversations.Interfaces;
using ChatApp.Domain.Messages;
using MediatR;

namespace ChatApp.Application.Conversations.Commands.SendMessage;

public class SendMessageCommandHandler : IRequestHandler<SendMessageCommand, MessageDto>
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

    public async Task<MessageDto> Handle(SendMessageCommand request, CancellationToken cancellationToken)
    {
        var currentUserId = _currentUserService.UserId;
        if (!currentUserId.HasValue)
        {
            throw new UnauthorizedException("User is not authenticated.", "UNAUTHORIZED");
        }

        // Resolve idempotent retries before loading the conversation. The existing message is scoped
        // to the authenticated sender, so this also lets retries succeed when the conversation is no
        // longer available through the conversation query.
        var existingMessage = await _conversationRepository.GetMessageBySenderAndIdempotencyKeyAsync(currentUserId.Value, request.IdempotencyKey, cancellationToken);
        if (existingMessage != null)
        {
            if (existingMessage.ConversationId != request.ConversationId || existingMessage.Content != request.Content)
                throw new ConflictException("Idempotency key already used with a different conversation or payload.", "IDEMPOTENCY_CONFLICT");
            return ToDto(existingMessage);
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

        var message = new Message(conversation.Id, currentUserId.Value, request.Content, request.IdempotencyKey);
        conversation.Touch();

        await _conversationRepository.AddMessageAsync(message, cancellationToken);

        try
        {
            await _conversationRepository.SaveChangesAsync(cancellationToken);
        }
        catch (Exception)
        {
            // Handle concurrent race where another request with the same idempotency key committed first
            var winningMessage = await _conversationRepository.GetMessageBySenderAndIdempotencyKeyAsync(currentUserId.Value, request.IdempotencyKey, cancellationToken);
            if (winningMessage != null)
            {
                if (winningMessage.ConversationId != request.ConversationId || winningMessage.Content != request.Content)
                {
                    throw new ConflictException("Idempotency key already used with a different conversation or payload.", "IDEMPOTENCY_CONFLICT");
                }

                return ToDto(winningMessage);
            }
            throw;
        }

        return ToDto(message);
    }

    private static MessageDto ToDto(Message message) => new(message.Id, message.ConversationId, message.SenderId, message.Content, message.CreatedAt);
}
