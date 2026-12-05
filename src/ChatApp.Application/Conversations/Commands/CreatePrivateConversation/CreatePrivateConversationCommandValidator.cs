using ChatApp.Application.Common.Interfaces;
using FluentValidation;

namespace ChatApp.Application.Conversations.Commands.CreatePrivateConversation;

public class CreatePrivateConversationCommandValidator : AbstractValidator<CreatePrivateConversationCommand>
{
    public CreatePrivateConversationCommandValidator(ICurrentUserService currentUserService)
    {
        RuleFor(x => x.TargetUserId)
            .NotEmpty().WithMessage("Target user ID is required.")
            .NotEqual(Guid.Empty).WithMessage("Target user ID cannot be empty.")
            .Must(targetUserId => targetUserId != currentUserService.UserId)
            .WithMessage("Cannot create a private conversation with yourself.");
    }
}
