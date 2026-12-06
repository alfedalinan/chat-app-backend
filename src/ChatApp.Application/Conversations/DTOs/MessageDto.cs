namespace ChatApp.Application.Conversations.DTOs;

public record MessageDto(
    Guid Id,
    Guid ConversationId,
    Guid SenderId,
    string Content,
    DateTimeOffset CreatedAt
);
