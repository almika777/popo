using Popo.Portfolio.Models;

namespace Popo.Portfolio.Position;

public interface IOpenPositionsService
{
    Task<PositionsPageResponse> GetAsync(CancellationToken cancellationToken);
}

public interface IPositionBuilderFactory
{
    IOpenPositionBuilder Get(string? bondType);
}

public interface IOpenPositionBuilder
{
    PositionResponse Build(OpenPositionBuildInput input);
}
