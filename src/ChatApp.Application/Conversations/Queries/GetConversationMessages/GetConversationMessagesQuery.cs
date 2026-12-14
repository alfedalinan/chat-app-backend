using ChatApp.Application.Conversations.DTOs;
using MediatR;

namespace ChatApp.Application.Conversations.Queries.GetConversationMessages;

public record GetConversationMessagesQuery(
    Guid ConversationId,
    int? PageSize,
    string? Cursor,
    bool Recovery = false
) : IRequest<PagedMessagesResponseDto>
{
    public const int DefaultPageSize = 50;
    public const int MinimumPageSize = 1;
    public const int MaximumPageSize = 100;
}
