using ChatApp.Application.Conversations.DTOs;

namespace ChatApp.Application.Conversations.Commands.CreatePrivateConversation;

public record CreatePrivateConversationResult(
    ConversationDto Conversation,
    bool IsCreated
);
