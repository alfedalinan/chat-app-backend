using ChatApp.Application.Conversations.DTOs;
using MediatR;

namespace ChatApp.Application.Conversations.Commands.SendMessage;

public record SendMessageCommand(
    Guid ConversationId,
    string Content,
    string? IdempotencyKey = null
) : IRequest<MessageDto>;
