namespace ChatApp.Application.Conversations.DTOs;

public record MessagePreviewDto(
    Guid Id,
    string Content,
    Guid SenderId,
    DateTimeOffset SentAt
);
