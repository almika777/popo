using Popo.MarketData.Persistence;
using Microsoft.EntityFrameworkCore;
using NUnit.Framework;
using Popo.MarketData.Issuers;
using Popo.Storage.Entities.Moex;
using Popo.Storage.Providers;

namespace Popo.Storage.Tests;

[TestFixture]
public sealed class IssuerLogoIssuerProviderTests
{
    private static int _nextId = -1_000_000;

    [Test]
    public async Task GetAllAsync_ReturnsIssuerIdsAndTitlesInTitleOrder()
    {
        var firstId = Interlocked.Decrement(ref _nextId);
        var secondId = Interlocked.Decrement(ref _nextId);
        var missingId = Interlocked.Decrement(ref _nextId);
        var factory = TestDatabase.ContextFactory;
        try
        {
            await using (var context = await factory.CreateDbContextAsync())
            {
                context.MoexEmitents.AddRange(
                    new MoexEmitentEntity { Id = secondId, Title = "Эмитент Б" },
                    new MoexEmitentEntity { Id = firstId, Title = "Эмитент А" });
                await context.SaveChangesAsync();
            }

            var provider = new IssuerLogoIssuerProvider(factory);
            var result = await provider.GetAllAsync(CancellationToken.None);

            Assert.That(result.Where(x => x.EmitterId == firstId || x.EmitterId == secondId), Is.EqualTo(new[]
            {
                new IssuerLogoIssuer(firstId, "Эмитент А"),
                new IssuerLogoIssuer(secondId, "Эмитент Б")
            }));
            Assert.That(await provider.ExistsAsync(firstId, CancellationToken.None), Is.True);
            Assert.That(await provider.ExistsAsync(missingId, CancellationToken.None), Is.False);
        }
        finally
        {
            await using var context = await factory.CreateDbContextAsync();
            await context.MoexEmitents.Where(x => x.Id == firstId || x.Id == secondId).ExecuteDeleteAsync();
        }
    }
}
