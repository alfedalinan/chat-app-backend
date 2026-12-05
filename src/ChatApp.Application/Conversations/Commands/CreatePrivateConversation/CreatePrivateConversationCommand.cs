using MediatR;

namespace ChatApp.Application.Conversations.Commands.CreatePrivateConversation;

public record CreatePrivateConversationCommand(
    Guid TargetUserId
) : IRequest<CreatePrivateConversationResult>;
