using FluentValidation;

namespace ChatApp.Application.Conversations.Commands.SendMessage;

public class SendMessageCommandValidator : AbstractValidator<SendMessageCommand>
{
    public SendMessageCommandValidator()
    {
        RuleFor(x => x.ConversationId)
            .NotEmpty().WithMessage("Conversation ID is required.");

        RuleFor(x => x.Content)
            .NotEmpty().WithMessage("Message content is required.")
            .Must(content => !string.IsNullOrWhiteSpace(content)).WithMessage("Message content cannot be whitespace only.")
            .MaximumLength(10000).WithMessage("Message content must not exceed 10000 characters.");

        RuleFor(x => x.IdempotencyKey)
            .Cascade(CascadeMode.Stop)
            .NotEmpty().WithMessage("Idempotency key is required.")
            .Must(key => !string.IsNullOrWhiteSpace(key)).WithMessage("Idempotency key is required.")
            .Must(key => key.Trim().Length <= 100).WithMessage("Idempotency key must not exceed 100 characters.");
    }
}
