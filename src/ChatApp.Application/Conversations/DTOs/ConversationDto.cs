namespace ChatApp.Application.Conversations.DTOs;

public record ConversationDto(
    Guid Id,
    bool IsGroup,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    List<ConversationParticipantDto> Participants,
    MessagePreviewDto? LatestMessage = null
);
