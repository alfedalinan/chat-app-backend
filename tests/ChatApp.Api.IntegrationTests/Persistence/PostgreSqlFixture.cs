using ChatApp.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace ChatApp.Api.IntegrationTests.Persistence;

public sealed class PostgreSqlFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _container = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase($"chatapp_test_{Guid.NewGuid():N}")
        .WithUsername("postgres")
        .WithPassword($"test_{Guid.NewGuid():N}")
        .Build();

    private DbContextOptions<AppDbContext>? _options;

    public string ConnectionString => _container.GetConnectionString();

    public async Task InitializeAsync()
    {
        try
        {
            await _container.StartAsync();

            var builder = new DbContextOptionsBuilder<AppDbContext>();
            builder.UseNpgsql(ConnectionString, options =>
                options.MigrationsAssembly(typeof(AppDbContext).Assembly.FullName));
            _options = builder.Options;

            await using var context = CreateDbContext();
            await context.Database.MigrateAsync();
        }
        catch
        {
            await _container.DisposeAsync();
            throw;
        }
    }

    public AppDbContext CreateDbContext()
    {
        if (_options is null)
        {
            throw new InvalidOperationException("The PostgreSQL fixture has not been initialized.");
        }

        return new AppDbContext(_options);
    }

    public async Task DisposeAsync()
    {
        await _container.DisposeAsync();
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class PostgreSqlCollection : ICollectionFixture<PostgreSqlFixture>
{
    public const string Name = "PostgreSQL persistence";
}
