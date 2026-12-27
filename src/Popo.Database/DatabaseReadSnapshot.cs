using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using Popo.Core;

namespace Popo.Storage;

/// <summary>Согласованный снимок PostgreSQL для чтения данных нескольких модулей.</summary>
public sealed class DatabaseReadSnapshot : IReadSnapshot, IAsyncDisposable
{
    private readonly PopoDbContext context;
    private readonly IDbContextTransaction transaction;

    private DatabaseReadSnapshot(PopoDbContext context, IDbContextTransaction transaction)
    {
        this.context = context;
        this.transaction = transaction;
    }

    public static async Task<DatabaseReadSnapshot> CreateAsync(
        IDbContextFactory<PopoDbContext> factory, CancellationToken cancellationToken)
    {
        var context = await factory.CreateDbContextAsync(cancellationToken);
        try
        {
            var transaction = await context.Database.BeginTransactionAsync(
                IsolationLevel.RepeatableRead, cancellationToken);
            return new DatabaseReadSnapshot(context, transaction);
        }
        catch
        {
            await context.DisposeAsync();
            throw;
        }
    }

    public static PopoDbContext GetContext(IReadSnapshot snapshot) =>
        snapshot is DatabaseReadSnapshot databaseSnapshot
            ? databaseSnapshot.context
            : throw new ArgumentException("Неизвестный тип снимка.", nameof(snapshot));

    public Task CommitAsync(CancellationToken cancellationToken) => transaction.CommitAsync(cancellationToken);

    public async ValueTask DisposeAsync()
    {
        try
        {
            await transaction.DisposeAsync();
        }
        finally
        {
            await context.DisposeAsync();
        }
    }
}
