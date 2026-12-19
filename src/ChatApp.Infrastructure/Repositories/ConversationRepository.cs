using ChatApp.Application.Common.Exceptions;
using ChatApp.Application.Conversations.DTOs;
using ChatApp.Application.Conversations.Interfaces;
using ChatApp.Domain.Conversations;
using ChatApp.Domain.Messages;
using ChatApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ChatApp.Infrastructure.Repositories;

public class ConversationRepository : IConversationRepository
{
    private readonly AppDbContext _context;

    public ConversationRepository(AppDbContext context)
    {
        _context = context;
    }

    public async Task<Conversation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return await _context.Conversations
            .Include(c => c.Participants)
            .ThenInclude(p => p.User)
            .FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
    }

    public async Task<Conversation?> GetPrivateConversationBetweenUsersAsync(Guid userId1, Guid userId2, CancellationToken cancellationToken = default)
    {
        var pairKey = string.CompareOrdinal(userId1.ToString("N"), userId2.ToString("N")) < 0
            ? $"{userId1:N}:{userId2:N}"
            : $"{userId2:N}:{userId1:N}";

        return await _context.Conversations
            .Where(c => !c.IsGroup && c.PrivatePairKey == pairKey)
            .Include(c => c.Participants)
            .ThenInclude(p => p.User)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<List<ConversationDto>> GetConversationsByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _context.Conversations
            .Where(c => c.Participants.Any(p => p.UserId == userId))
            .OrderByDescending(c => c.UpdatedAt)
            .Select(c => new ConversationDto(
                c.Id,
                c.IsGroup,
                c.CreatedAt,
                c.UpdatedAt,
                c.Participants.Select(p => new ConversationParticipantDto(
                    p.UserId,
                    p.User != null ? p.User.Username : string.Empty,
                    p.User != null ? p.User.Email : string.Empty,
                    p.JoinedAt
                )).ToList(),
                c.Messages
                    .OrderByDescending(m => m.CreatedAt)
                    .ThenByDescending(m => m.Id)
                    .Select(m => new MessagePreviewDto(
                        m.Id,
                        m.Content,
                        m.SenderId,
                        m.CreatedAt
                    ))
                    .FirstOrDefault()
            ))
            .ToListAsync(cancellationToken);
    }

    public async Task AddAsync(Conversation conversation, CancellationToken cancellationToken = default)
    {
        await _context.Conversations.AddAsync(conversation, cancellationToken);
    }

    public async Task AddMessageAsync(Message message, CancellationToken cancellationToken = default)
    {
        await _context.Messages.AddAsync(message, cancellationToken);
    }

    public async Task<Message?> GetMessageBySenderAndIdempotencyKeyAsync(Guid senderId, string idempotencyKey, CancellationToken cancellationToken = default)
    {
        return await _context.Messages
            .FirstOrDefaultAsync(m => m.SenderId == senderId && m.IdempotencyKey == idempotencyKey, cancellationToken);
    }

    public async Task<(List<Message> Messages, bool HasNextPage)> GetConversationMessagesAsync(
        Guid conversationId,
        int pageSize,
        DateTimeOffset? cursorCreatedAt,
        Guid? cursorId,
        bool recovery = false,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Messages
            .Where(m => m.ConversationId == conversationId);

        if (cursorCreatedAt.HasValue && cursorId.HasValue)
        {
            query = recovery
                ? query.Where(m => m.CreatedAt > cursorCreatedAt.Value ||
                    (m.CreatedAt == cursorCreatedAt.Value && m.Id.CompareTo(cursorId.Value) > 0))
                : query.Where(m => m.CreatedAt < cursorCreatedAt.Value ||
                    (m.CreatedAt == cursorCreatedAt.Value && m.Id.CompareTo(cursorId.Value) < 0));
        }

        var ordered = recovery
            ? query.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id)
            : query.OrderByDescending(m => m.CreatedAt).ThenByDescending(m => m.Id);

        var fetched = await ordered
            .Take(pageSize + 1)
            .ToListAsync(cancellationToken);

        bool hasNextPage = fetched.Count > pageSize;
        var messages = fetched.Take(pageSize).ToList();

        if (!recovery) messages.Reverse();

        return (messages, hasNextPage);
    }

    public async Task<Message?> GetLatestConversationMessageAsync(Guid conversationId, CancellationToken cancellationToken = default)
    {
        return await _context.Messages
            .Where(m => m.ConversationId == conversationId)
            .OrderByDescending(m => m.CreatedAt)
            .ThenByDescending(m => m.Id)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await _context.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException exception) when (IsPrivatePairUniqueViolation(exception))
        {
            foreach (var entry in _context.ChangeTracker.Entries<Conversation>()
                         .Where(entry => entry.State == EntityState.Added))
            {
                entry.State = EntityState.Detached;
            }

            throw new PrivateConversationPairConflictException(exception);
        }
        catch (DbUpdateException exception) when (IsMessageIdempotencyUniqueViolation(exception))
        {
            foreach (var entry in _context.ChangeTracker.Entries<Message>()
                         .Where(entry => entry.State == EntityState.Added))
            {
                entry.State = EntityState.Detached;
            }

            foreach (var entry in _context.ChangeTracker.Entries<Conversation>()
                         .Where(entry => entry.State == EntityState.Modified))
            {
                entry.State = EntityState.Unchanged;
            }

            throw new MessageIdempotencyConflictException(exception);
        }
    }

    private static bool IsPrivatePairUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException postgresException
            && postgresException.SqlState == PostgresErrorCodes.UniqueViolation
            && postgresException.ConstraintName == "IX_Conversations_PrivatePairKey";
    }

    private static bool IsMessageIdempotencyUniqueViolation(DbUpdateException exception)
    {
        return exception.InnerException is PostgresException postgresException
            && postgresException.SqlState == PostgresErrorCodes.UniqueViolation
            && postgresException.ConstraintName == "IX_Messages_SenderId_IdempotencyKey";
    }
}
