using NUnit.Framework;
using Popo.Api;
using Popo.Core.Portfolio;

namespace Popo.Tests;

public sealed class PortfoliosServiceTests
{
    [Test]
    public async Task CreatingPortfolio_ReturnsItInTheList()
    {
        var type = typeof(ApiServiceCollectionExtensions).Assembly.GetType("Popo.Api.Services.PortfoliosService");
        Assert.That(type, Is.Not.Null);
        var provider = new InMemoryPortfoliosProvider();
        var service = Activator.CreateInstance(type!, provider)!;
        var created = await (Task<PortfolioRecord>)type!.GetMethod("CreateAsync")!.Invoke(service, ["  ИИС  ", CancellationToken.None])!;
        var list = await (Task<IReadOnlyList<PortfolioRecord>>)type.GetMethod("GetAsync")!.Invoke(service, [CancellationToken.None])!;
        Assert.That(created.Name, Is.EqualTo("ИИС"));
        Assert.That(list.Select(item => item.Name), Does.Contain("ИИС"));
    }

    private sealed class InMemoryPortfoliosProvider : IPortfoliosProvider
    {
        private readonly List<PortfolioRecord> _items = [new(1, "Основной")];
        public Task<IReadOnlyList<PortfolioRecord>> GetAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<PortfolioRecord>>(_items.ToArray());
        public Task<PortfolioRecord> AddAsync(string name, CancellationToken cancellationToken)
        {
            var item = new PortfolioRecord(_items.Count + 1, name);
            _items.Add(item);
            return Task.FromResult(item);
        }
    }
}
