using NUnit.Framework;
using Popo.Core.Portfolio;
using Popo.Core.Portfolio.ClosedSessions;
using Popo.Storage;

namespace Popo.Tests;

public sealed class AllPortfoliosClosedSessionsTests
{
    [Test]
    public async Task Recalculation_ProcessesEveryPortfolioSeparately()
    {
        var type = typeof(ClosedPositionSessionsService).Assembly.GetType("Popo.Core.Portfolio.ClosedSessions.AllPortfoliosClosedSessionsService");
        Assert.That(type, Is.Not.Null);
        var selection = new PortfolioSelection();
        var source = new Source(selection);
        var output = new Output(selection);
        var calculator = new ClosedPositionSessionsService(source, output);
        var service = Activator.CreateInstance(type!, new Portfolios(), selection, calculator)!;
        await (Task)type!.GetMethod("RecalculateAsync")!.Invoke(service, [CancellationToken.None])!;

        Assert.That(source.ReadIds, Is.EqualTo(new[] { 1, 2 }));
        Assert.That(output.WrittenIds, Is.EqualTo(new[] { 1, 2 }));
    }

    [Test]
    public void Recalculation_ContinuesAfterOnePortfolioFailsAndReportsTheFailure()
    {
        var selection = new PortfolioSelection { Id = 7 };
        var source = new Source(selection, failId: 1);
        var output = new Output(selection);
        var service = new AllPortfoliosClosedSessionsService(new Portfolios(), selection, new ClosedPositionSessionsService(source, output));

        var error = Assert.ThrowsAsync<AggregateException>(() => service.RecalculateAsync(CancellationToken.None));
        Assert.That(error!.ToString(), Does.Contain("1"));
        Assert.That(source.ReadIds, Is.EqualTo(new[] { 1, 2 }));
        Assert.That(output.WrittenIds, Is.EqualTo(new[] { 2 }));
        Assert.That(selection.Id, Is.EqualTo(7));
    }

    private sealed class Portfolios : IPortfoliosProvider
    {
        public Task<IReadOnlyList<PortfolioRecord>> GetAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<PortfolioRecord>>([new(1, "A"), new(2, "B")]);
        public Task<PortfolioRecord> AddAsync(string name, CancellationToken cancellationToken) => throw new NotSupportedException();
    }

    private sealed class Source(IPortfolioSelection selection, int? failId = null) : IClosedPositionSessionSourceProvider
    {
        public List<int> ReadIds { get; } = [];
        public Task<IReadOnlyList<ClosedSessionInstrument>> GetAsync(DateOnly asOf, CancellationToken cancellationToken)
        {
            ReadIds.Add(selection.Id);
            if (selection.Id == failId) throw new InvalidOperationException("Некорректная последовательность сделок");
            return Task.FromResult<IReadOnlyList<ClosedSessionInstrument>>([]);
        }
    }

    private sealed class Output(IPortfolioSelection selection) : IClosedPositionSessionsProvider
    {
        public List<int> WrittenIds { get; } = [];
        public Task<IReadOnlyList<ClosedPositionSession>> GetAsync(CancellationToken cancellationToken) => throw new NotSupportedException();
        public Task ReplaceAsync(IReadOnlyList<ClosedPositionSession> sessions, CancellationToken cancellationToken)
        {
            WrittenIds.Add(selection.Id);
            return Task.CompletedTask;
        }
    }
}
