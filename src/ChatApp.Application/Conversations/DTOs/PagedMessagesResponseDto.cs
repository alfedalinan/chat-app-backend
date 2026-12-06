namespace ChatApp.Application.Conversations.DTOs;

public record PagedMessagesResponseDto(
    List<MessageDto> Messages,
    string? NextCursor
);
