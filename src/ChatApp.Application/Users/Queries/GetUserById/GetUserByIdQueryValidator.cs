using ChatApp.Application.Common.Interfaces;
using FluentValidation;

namespace ChatApp.Application.Users.Queries.GetUserById;

public class GetUserByIdQueryValidator : AbstractValidator<GetUserByIdQuery>
{
    public GetUserByIdQueryValidator(ICurrentUserService currentUserService)
    {
        RuleFor(x => x.TargetUserId)
            .NotEmpty().WithMessage("Target user ID is required.")
            .NotEqual(Guid.Empty).WithMessage("Target user ID cannot be empty.")
            .Must(targetUserId => targetUserId != currentUserService.UserId)
            .WithMessage("User cannot select themselves as a peer");
    }
}
