using ChatApp.Application.Conversations.DTOs;
using MediatR;

namespace ChatApp.Application.Conversations.Queries.GetConversationMessages;

public record GetConversationMessagesQuery(
    Guid ConversationId,
    int? PageSize,
    string? Cursor,
    bool Recovery = false
) : IRequest<PagedMessagesResponseDto>;
