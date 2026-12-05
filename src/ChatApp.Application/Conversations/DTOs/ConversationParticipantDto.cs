namespace ChatApp.Application.Conversations.DTOs;

public record ConversationParticipantDto(
    Guid UserId,
    string Username,
    string Email,
    DateTimeOffset JoinedAt
);
