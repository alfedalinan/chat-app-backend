using ChatApp.Application.Common.Exceptions;
using ChatApp.Application.Common.Interfaces;
using ChatApp.Application.Conversations.DTOs;
using ChatApp.Application.Conversations.Interfaces;
using FluentValidation;
using MediatR;

namespace ChatApp.Application.Conversations.Queries.GetConversationMessages;

public class GetConversationMessagesQueryHandler : IRequestHandler<GetConversationMessagesQuery, PagedMessagesResponseDto>
{
    private readonly IConversationRepository _conversationRepository;
    private readonly ICurrentUserService _currentUserService;

    public GetConversationMessagesQueryHandler(
        IConversationRepository conversationRepository,
        ICurrentUserService currentUserService)
    {
        _conversationRepository = conversationRepository;
        _currentUserService = currentUserService;
    }

    public async Task<PagedMessagesResponseDto> Handle(GetConversationMessagesQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUserService.UserId;
        if (!userId.HasValue)
        {
            throw new UnauthorizedException("Unauthorized.", "UNAUTHORIZED");
        }

        if (request.PageSize is < GetConversationMessagesQuery.MinimumPageSize or > GetConversationMessagesQuery.MaximumPageSize)
        {
            throw new ValidationException($"Page size must be between {GetConversationMessagesQuery.MinimumPageSize} and {GetConversationMessagesQuery.MaximumPageSize}.");
        }

        int pageSize = request.PageSize ?? GetConversationMessagesQuery.DefaultPageSize;

        var conversation = await _conversationRepository.GetByIdAsync(request.ConversationId, cancellationToken);
        if (conversation == null || !conversation.Participants.Any(p => p.UserId == userId.Value))
        {
            throw new NotFoundException($"Conversation with ID '{request.ConversationId}' was not found.", "CONVERSATION_NOT_FOUND");
        }

        DateTimeOffset? cursorCreatedAt = null;
        Guid? cursorId = null;

        if (!string.IsNullOrEmpty(request.Cursor))
        {
            try
            {
                var bytes = Convert.FromBase64String(request.Cursor);
                var decoded = System.Text.Encoding.UTF8.GetString(bytes);
                var parts = decoded.Split('|');
                if (parts.Length == 2
                    && long.TryParse(parts[0], out var ticks)
                    && ticks >= DateTimeOffset.MinValue.UtcTicks
                    && ticks <= DateTimeOffset.MaxValue.UtcTicks
                    && Guid.TryParse(parts[1], out var id))
                {
                    cursorCreatedAt = new DateTimeOffset(ticks, TimeSpan.Zero);
                    cursorId = id;
                }
                else
                {
                    throw new ValidationException("Invalid continuation cursor format.");
                }
            }
            catch (Exception ex) when (ex is not ValidationException)
            {
                throw new ValidationException("Invalid continuation cursor format.");
            }
        }

        var (messages, hasNextPage) = await _conversationRepository.GetConversationMessagesAsync(
            request.ConversationId,
            pageSize,
            cursorCreatedAt,
            cursorId,
            request.Recovery,
            cancellationToken);

        var messageDtos = messages.Select(m => new MessageDto(
            m.Id,
            m.ConversationId,
            m.SenderId,
            m.Content,
            m.CreatedAt
        )).ToList();

        string? nextCursor = null;
        if (request.Recovery)
        {
            var boundaryMessage = messages.LastOrDefault();
            if (boundaryMessage == null && cursorCreatedAt.HasValue && cursorId.HasValue)
            {
                nextCursor = EncodeCursor(cursorCreatedAt.Value, cursorId.Value);
            }
            else if (boundaryMessage == null)
            {
                var latest = await _conversationRepository.GetLatestConversationMessageAsync(request.ConversationId, cancellationToken);
                nextCursor = latest == null
                    ? EncodeCursor(DateTimeOffset.MinValue, Guid.Empty)
                    : EncodeCursor(latest.CreatedAt, latest.Id);
            }
            else
            {
                nextCursor = EncodeCursor(boundaryMessage.CreatedAt, boundaryMessage.Id);
            }
        }
        else if (hasNextPage && messages.Count > 0)
        {
            var boundaryMessage = messages.First();
            nextCursor = EncodeCursor(boundaryMessage.CreatedAt, boundaryMessage.Id);
        }

        return new PagedMessagesResponseDto(messageDtos, nextCursor);
    }

    private static string EncodeCursor(DateTimeOffset createdAt, Guid id)
    {
        var rawCursor = $"{createdAt.ToUniversalTime().Ticks}|{id}";
        return Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(rawCursor));
    }
}
