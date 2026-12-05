using ChatApp.Application.Common.Exceptions;
using ChatApp.Application.Common.Interfaces;
using ChatApp.Application.Conversations.DTOs;
using ChatApp.Application.Conversations.Interfaces;
using MediatR;

namespace ChatApp.Application.Conversations.Queries.GetConversationById;

public class GetConversationByIdQueryHandler : IRequestHandler<GetConversationByIdQuery, ConversationDto>
{
    private readonly IConversationRepository _conversationRepository;
    private readonly ICurrentUserService _currentUserService;

    public GetConversationByIdQueryHandler(
        IConversationRepository conversationRepository,
        ICurrentUserService currentUserService)
    {
        _conversationRepository = conversationRepository;
        _currentUserService = currentUserService;
    }

    public async Task<ConversationDto> Handle(GetConversationByIdQuery request, CancellationToken cancellationToken)
    {
        var userId = _currentUserService.UserId;
        if (!userId.HasValue)
        {
            throw new UnauthorizedException("Unauthorized.", "UNAUTHORIZED");
        }

        var conversation = await _conversationRepository.GetByIdAsync(request.ConversationId, cancellationToken);
        if (conversation == null || !conversation.Participants.Any(p => p.UserId == userId.Value))
        {
            throw new NotFoundException($"Conversation with ID '{request.ConversationId}' was not found.");
        }

        return new ConversationDto(
            conversation.Id,
            conversation.IsGroup,
            conversation.CreatedAt,
            conversation.UpdatedAt,
            conversation.Participants.Select(p => new ConversationParticipantDto(
                p.UserId,
                p.User?.Username ?? string.Empty,
                p.User?.Email ?? string.Empty,
                p.JoinedAt)).ToList(),
            null);
    }
}
