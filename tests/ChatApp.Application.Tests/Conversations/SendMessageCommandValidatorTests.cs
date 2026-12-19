using ChatApp.Application.Conversations.Commands.SendMessage;
using FluentAssertions;

namespace ChatApp.Application.Tests.Conversations;

public class SendMessageCommandValidatorTests
{
    private readonly SendMessageCommandValidator _validator = new();

    [Fact]
    public async Task Validate_ShouldPassForValidContentAndKey()
    {
        var command = new SendMessageCommand(Guid.NewGuid(), "Hello", "request-123");

        var result = await _validator.ValidateAsync(command);

        result.IsValid.Should().BeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("\t\r\n")]
    public async Task Validate_ShouldRejectEmptyOrWhitespaceContent(string content)
    {
        var command = new SendMessageCommand(Guid.NewGuid(), content, "request-123");

        var result = await _validator.ValidateAsync(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == nameof(SendMessageCommand.Content));
    }

    [Fact]
    public async Task Validate_ShouldRejectContentOver10000Characters()
    {
        var command = new SendMessageCommand(Guid.NewGuid(), new string('a', 10001), "request-123");

        var result = await _validator.ValidateAsync(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == nameof(SendMessageCommand.Content));
    }

    [Fact]
    public async Task Validate_ShouldRejectEmptyConversationId()
    {
        var command = new SendMessageCommand(Guid.Empty, "Hello", "request-123");

        var result = await _validator.ValidateAsync(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == nameof(SendMessageCommand.ConversationId));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" ")]
    public async Task Validate_ShouldRejectMissingOrWhitespaceIdempotencyKey(string? idempotencyKey)
    {
        var command = new SendMessageCommand(Guid.NewGuid(), "Hello", idempotencyKey!);

        var result = await _validator.ValidateAsync(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == nameof(SendMessageCommand.IdempotencyKey));
    }

    [Fact]
    public async Task Validate_ShouldRejectIdempotencyKeyOver100Characters()
    {
        var command = new SendMessageCommand(Guid.NewGuid(), "Hello", new string('k', 101));

        var result = await _validator.ValidateAsync(command);

        result.IsValid.Should().BeFalse();
        result.Errors.Should().Contain(error => error.PropertyName == nameof(SendMessageCommand.IdempotencyKey));
    }
}
