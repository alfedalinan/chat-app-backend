using ChatApp.Application.Conversations.DTOs;
using ChatApp.Domain.Conversations;
using ChatApp.Domain.Messages;

namespace ChatApp.Application.Conversations.Interfaces;

public interface IConversationRepository
{
    Task<Conversation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<Conversation?> GetPrivateConversationBetweenUsersAsync(Guid userId1, Guid userId2, CancellationToken cancellationToken = default);
    Task<List<ConversationDto>> GetConversationsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task AddAsync(Conversation conversation, CancellationToken cancellationToken = default);
    Task AddMessageAsync(Message message, CancellationToken cancellationToken = default);
    Task<Message?> GetMessageBySenderAndIdempotencyKeyAsync(Guid senderId, string idempotencyKey, CancellationToken cancellationToken = default);
    Task<(List<Message> Messages, bool HasNextPage)> GetConversationMessagesAsync(
        Guid conversationId,
        int pageSize,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        bool recovery = false,
        CancellationToken cancellationToken = default);
    Task<Message?> GetLatestConversationMessageAsync(Guid conversationId, CancellationToken cancellationToken = default);
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
