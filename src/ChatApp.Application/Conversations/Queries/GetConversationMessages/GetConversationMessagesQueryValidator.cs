using FluentValidation;

namespace ChatApp.Application.Conversations.Queries.GetConversationMessages;

public class GetConversationMessagesQueryValidator : AbstractValidator<GetConversationMessagesQuery>
{
    public GetConversationMessagesQueryValidator()
    {
        RuleFor(x => x.ConversationId)
            .NotEmpty().WithMessage("Conversation ID is required.");

        RuleFor(x => x.PageSize)
            .InclusiveBetween(GetConversationMessagesQuery.MinimumPageSize, GetConversationMessagesQuery.MaximumPageSize)
            .WithMessage($"Page size must be between {GetConversationMessagesQuery.MinimumPageSize} and {GetConversationMessagesQuery.MaximumPageSize}.")
            .When(x => x.PageSize.HasValue);

        RuleFor(x => x.Cursor)
            .Must(BeAValidCursor)
            .WithMessage("Invalid continuation cursor format.")
            .When(x => !string.IsNullOrEmpty(x.Cursor));
    }

    private bool BeAValidCursor(string? cursor)
    {
        if (string.IsNullOrEmpty(cursor)) return true;
        try
        {
            var bytes = Convert.FromBase64String(cursor);
            var decoded = System.Text.Encoding.UTF8.GetString(bytes);
            var parts = decoded.Split('|');
            if (parts.Length != 2) return false;
            return long.TryParse(parts[0], out var ticks)
                && ticks >= DateTimeOffset.MinValue.UtcTicks
                && ticks <= DateTimeOffset.MaxValue.UtcTicks
                && Guid.TryParse(parts[1], out _);
        }
        catch
        {
            return false;
        }
    }
}
