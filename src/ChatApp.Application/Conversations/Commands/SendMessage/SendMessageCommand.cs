using ChatApp.Application.Conversations.DTOs;
using MediatR;

namespace ChatApp.Application.Conversations.Commands.SendMessage;

public record SendMessageCommand(
    Guid ConversationId,
    string Content,
    string IdempotencyKey
) : IRequest<SendMessageResult>;

public record SendMessageResult(MessageDto Message, bool WasCreated);
