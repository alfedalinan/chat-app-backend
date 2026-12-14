using ChatApp.Application.Common.Exceptions;
using ChatApp.Application.Common.Interfaces;
using ChatApp.Application.Conversations.DTOs;
using ChatApp.Application.Conversations.Interfaces;
using ChatApp.Domain.Conversations;
using MediatR;

namespace ChatApp.Application.Conversations.Commands.CreatePrivateConversation;

public class CreatePrivateConversationCommandHandler : IRequestHandler<CreatePrivateConversationCommand, CreatePrivateConversationResult>
{
    private readonly IConversationRepository _conversationRepository;
    private readonly IUserRepository _userRepository;
    private readonly ICurrentUserService _currentUserService;

    public CreatePrivateConversationCommandHandler(
        IConversationRepository conversationRepository,
        IUserRepository userRepository,
        ICurrentUserService currentUserService)
    {
        _conversationRepository = conversationRepository;
        _userRepository = userRepository;
        _currentUserService = currentUserService;
    }

    public async Task<CreatePrivateConversationResult> Handle(CreatePrivateConversationCommand request, CancellationToken cancellationToken)
    {
        var currentUserId = _currentUserService.UserId;
        if (!currentUserId.HasValue)
        {
            throw new UnauthorizedException("User is not authenticated.", "UNAUTHORIZED");
        }

        if (request.TargetUserId == currentUserId.Value || request.TargetUserId == Guid.Empty)
        {
            throw new ConflictException(
                request.TargetUserId == Guid.Empty ? "Target user ID is required." : "Cannot create a private conversation with yourself.",
                request.TargetUserId == Guid.Empty ? "INVALID_TARGET_ID" : "SELF_CONVERSATION");
        }

        var targetUser = await _userRepository.GetByIdAsync(request.TargetUserId, cancellationToken);
        if (targetUser == null)
        {
            throw new NotFoundException($"User with ID '{request.TargetUserId}' was not found.", "USER_NOT_FOUND");
        }

        var existingConversation = await _conversationRepository.GetPrivateConversationBetweenUsersAsync(currentUserId.Value, request.TargetUserId, cancellationToken);

        if (existingConversation != null)
        {
            var participantDtos = existingConversation.Participants
                .Select(p => new ConversationParticipantDto(
                    p.UserId,
                    p.User?.Username ?? string.Empty,
                    p.User?.Email ?? string.Empty,
                    p.JoinedAt))
                .ToList();

            var dto = new ConversationDto(
                existingConversation.Id,
                existingConversation.IsGroup,
                existingConversation.CreatedAt,
                existingConversation.UpdatedAt,
                participantDtos);

            return new CreatePrivateConversationResult(dto, IsCreated: false);
        }

        var conversation = new Conversation(Guid.NewGuid(), isGroup: false);
        conversation.SetPrivatePairKey(currentUserId.Value, request.TargetUserId);
        conversation.AddParticipant(currentUserId.Value);
        conversation.AddParticipant(request.TargetUserId);

        await _conversationRepository.AddAsync(conversation, cancellationToken);

        try
        {
            await _conversationRepository.SaveChangesAsync(cancellationToken);
        }
        catch (PrivateConversationPairConflictException)
        {
            var winningConversation = await _conversationRepository
                .GetPrivateConversationBetweenUsersAsync(currentUserId.Value, request.TargetUserId, cancellationToken);

            if (winningConversation == null)
            {
                throw;
            }

            var winningParticipantDtos = winningConversation.Participants
                .Select(p => new ConversationParticipantDto(
                    p.UserId,
                    p.User?.Username ?? string.Empty,
                    p.User?.Email ?? string.Empty,
                    p.JoinedAt))
                .ToList();

            var winningDto = new ConversationDto(
                winningConversation.Id,
                winningConversation.IsGroup,
                winningConversation.CreatedAt,
                winningConversation.UpdatedAt,
                winningParticipantDtos);

            return new CreatePrivateConversationResult(winningDto, IsCreated: false);
        }

        var createdConversation = await _conversationRepository.GetByIdAsync(conversation.Id, cancellationToken);
        
        var participantsList = createdConversation?.Participants ?? conversation.Participants;
        
        var newParticipantDtos = new List<ConversationParticipantDto>();
        foreach (var p in participantsList)
        {
            var u = p.User ?? await _userRepository.GetByIdAsync(p.UserId, cancellationToken);
            newParticipantDtos.Add(new ConversationParticipantDto(
                p.UserId,
                u?.Username ?? string.Empty,
                u?.Email ?? string.Empty,
                p.JoinedAt));
        }

        var newDto = new ConversationDto(
            conversation.Id,
            conversation.IsGroup,
            conversation.CreatedAt,
            conversation.UpdatedAt,
            newParticipantDtos);

        return new CreatePrivateConversationResult(newDto, IsCreated: true);
    }
}
