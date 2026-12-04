using FluentValidation;

namespace ChatApp.Application.Users.Queries.SearchUsers;

public class SearchUsersQueryValidator : AbstractValidator<SearchUsersQuery>
{
    public SearchUsersQueryValidator()
    {
        RuleFor(x => x.Query)
            .NotEmpty().WithMessage("Search query is required.")
            .MinimumLength(1).WithMessage("Search query must be at least 1 character long.")
            .MaximumLength(100).WithMessage("Search query cannot exceed 100 characters.");

        RuleFor(x => x.Limit)
            .GreaterThan(0).When(x => x.Limit.HasValue).WithMessage("Limit must be greater than 0.")
            .LessThanOrEqualTo(50).When(x => x.Limit.HasValue).WithMessage("Limit cannot exceed 50.");

        RuleFor(x => x.Offset)
            .GreaterThanOrEqualTo(0).When(x => x.Offset.HasValue).WithMessage("Offset cannot be negative.");
    }
}
