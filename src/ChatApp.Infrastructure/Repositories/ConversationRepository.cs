using ChatApp.Application.Conversations.DTOs;
using ChatApp.Application.Conversations.Interfaces;
using ChatApp.Domain.Conversations;
using ChatApp.Domain.Messages;
using ChatApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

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
        var conversations = await _context.Conversations
            .Where(c => !c.IsGroup)
            .Include(c => c.Participants)
            .ThenInclude(p => p.User)
            .ToListAsync(cancellationToken);

        return conversations.FirstOrDefault(c => 
            c.Participants.Count == 2 && 
            c.Participants.Any(p => p.UserId == userId1) && 
            c.Participants.Any(p => p.UserId == userId2));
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
        return await _context.SaveChangesAsync(cancellationToken);
    }
}
