using ChatApp.Domain.Conversations;
using ChatApp.Domain.Messages;
using ChatApp.Domain.Users;
using ChatApp.Infrastructure.Persistence;
using ChatApp.Infrastructure.Repositories;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace ChatApp.Api.IntegrationTests.Persistence;

[Collection(PostgreSqlCollection.Name)]
public sealed class PostgreSqlPersistenceTests
{
    private readonly PostgreSqlFixture _fixture;

    public PostgreSqlPersistenceTests(PostgreSqlFixture fixture)
    {
        _fixture = fixture;
    }

    [Fact]
    public async Task Migrations_ShouldApplyAllCheckedInMigrationsToExpectedSchema()
    {
        await using var context = _fixture.CreateDbContext();

        (await context.Database.GetPendingMigrationsAsync()).Should().BeEmpty();
        (await context.Database.GetAppliedMigrationsAsync()).Should().HaveCount(4);

        var tables = await context.Database.SqlQueryRaw<string>(
                "SELECT table_name FROM information_schema.tables WHERE table_schema = 'public' ORDER BY table_name")
            .ToListAsync();

        tables.Should().Contain(new[] { "__EFMigrationsHistory", "Users", "Conversations", "ConversationParticipants", "Messages" });

        var indexes = await context.Database.SqlQueryRaw<string>(
                "SELECT indexname FROM pg_indexes WHERE schemaname = 'public'")
            .ToListAsync();

        indexes.Should().Contain("IX_Users_Username");
        indexes.Should().Contain("IX_Users_Email");
        indexes.Should().Contain("IX_Conversations_PrivatePairKey");
        indexes.Should().Contain("IX_Messages_SenderId_IdempotencyKey");
    }

    [Fact]
    public async Task Repositories_ShouldPersistAndReloadMvpRelationships()
    {
        var firstUser = NewUser("first");
        var secondUser = NewUser("second");

        await using (var writeContext = _fixture.CreateDbContext())
        {
            var users = new UserRepository(writeContext);
            await users.AddAsync(firstUser);
            await users.AddAsync(secondUser);
            await users.SaveChangesAsync();

            var conversation = new Conversation(Guid.NewGuid());
            conversation.SetPrivatePairKey(firstUser.Id, secondUser.Id);
            conversation.AddParticipant(firstUser.Id);
            conversation.AddParticipant(secondUser.Id);

            var conversations = new ConversationRepository(writeContext);
            await conversations.AddAsync(conversation);
            await conversations.AddMessageAsync(new Message(
                conversation.Id, firstUser.Id, "hello from PostgreSQL", "mvp-message-key"));
            await conversations.SaveChangesAsync();
        }

        await using var readContext = _fixture.CreateDbContext();
        var userRepository = new UserRepository(readContext);
        var conversationRepository = new ConversationRepository(readContext);

        (await userRepository.GetByUsernameAsync(firstUser.Username)).Should().NotBeNull();
        (await userRepository.GetByEmailAsync(secondUser.Email)).Should().NotBeNull();

        var reloaded = await conversationRepository.GetByIdAsync(
            (await conversationRepository.GetPrivateConversationBetweenUsersAsync(firstUser.Id, secondUser.Id))!.Id);

        reloaded.Should().NotBeNull();
        reloaded!.Participants.Should().HaveCount(2);
        reloaded.Participants.Select(p => p.User.Username).Should().BeEquivalentTo("first", "second");

        var message = await conversationRepository.GetLatestConversationMessageAsync(reloaded.Id);
        message.Should().NotBeNull();
        message!.Content.Should().Be("hello from PostgreSQL");
        message.SenderId.Should().Be(firstUser.Id);
        (await conversationRepository.GetMessageBySenderAndIdempotencyKeyAsync(firstUser.Id, "mvp-message-key"))
            .Should().NotBeNull();
    }

    [Fact]
    public async Task Database_ShouldRejectDuplicateUsernameAndEmail()
    {
        var existing = NewUser("duplicate");
        await using var context = _fixture.CreateDbContext();
        context.Users.Add(existing);
        await context.SaveChangesAsync();

        context.Users.Add(new User(Guid.NewGuid(), existing.Username, $"other-{Guid.NewGuid():N}@example.com", "hash"));
        var duplicateUsername = () => context.SaveChangesAsync();
        (await duplicateUsername.Should().ThrowAsync<DbUpdateException>())
            .Which.InnerException.Should().BeOfType<PostgresException>();

        context.ChangeTracker.Clear();
        context.Users.Add(new User(Guid.NewGuid(), $"other-{Guid.NewGuid():N}", existing.Email, "hash"));
        (await context.Invoking(c => c.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>())
            .Which.InnerException.Should().BeOfType<PostgresException>();
    }

    [Fact]
    public async Task Database_ShouldRejectDuplicatePrivateConversationPair()
    {
        var first = NewUser("pair-first");
        var second = NewUser("pair-second");
        await using var context = _fixture.CreateDbContext();
        context.Users.AddRange(first, second);

        context.Conversations.AddRange(
            NewConversation(first.Id, second.Id),
            NewConversation(first.Id, second.Id));

        (await context.Invoking(c => c.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>())
            .Which.InnerException.Should().BeOfType<PostgresException>();
    }

    [Fact]
    public async Task Database_ShouldRejectDuplicateMessageIdempotencyKey()
    {
        var user = NewUser("message-owner");
        var conversation = new Conversation(Guid.NewGuid());
        conversation.AddParticipant(user.Id);
        await using var context = _fixture.CreateDbContext();
        context.Users.Add(user);
        context.Conversations.Add(conversation);
        context.Messages.AddRange(
            new Message(conversation.Id, user.Id, "one", "same-key"),
            new Message(conversation.Id, user.Id, "two", "same-key"));

        (await context.Invoking(c => c.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>())
            .Which.InnerException.Should().BeOfType<PostgresException>();
    }

    [Fact]
    public async Task Database_ShouldRejectOrphanedParticipantAndMessageReferences()
    {
        await using var participantContext = _fixture.CreateDbContext();
        participantContext.ConversationParticipants.Add(new ConversationParticipant(Guid.NewGuid(), Guid.NewGuid()));
        (await participantContext.Invoking(c => c.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>())
            .Which.InnerException.Should().BeOfType<PostgresException>();

        await using var messageContext = _fixture.CreateDbContext();
        messageContext.Messages.Add(new Message(Guid.NewGuid(), Guid.NewGuid(), "orphan", "orphan-key"));
        (await messageContext.Invoking(c => c.SaveChangesAsync()).Should().ThrowAsync<DbUpdateException>())
            .Which.InnerException.Should().BeOfType<PostgresException>();
    }

    private static User NewUser(string prefix)
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        return new User(Guid.NewGuid(), $"{prefix}-{suffix}", $"{prefix}-{suffix}@example.com", "hash");
    }

    private static Conversation NewConversation(Guid firstUserId, Guid secondUserId)
    {
        var conversation = new Conversation(Guid.NewGuid());
        conversation.SetPrivatePairKey(firstUserId, secondUserId);
        conversation.AddParticipant(firstUserId);
        conversation.AddParticipant(secondUserId);
        return conversation;
    }

}
