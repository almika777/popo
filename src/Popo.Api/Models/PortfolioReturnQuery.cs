using Microsoft.AspNetCore.Mvc;
using Popo.Portfolio.Returns;

namespace Popo.Api.Models;

public sealed class PortfolioReturnQuery
{
    [FromQuery(Name = "from")]
    public DateOnly From { get; init; }

    [FromQuery(Name = "to")]
    public DateOnly To { get; init; }

    [FromQuery(Name = "includeLqdt")]
    public bool IncludeLqdt { get; init; } = true;

    [FromQuery(Name = "includeIndexedBond")]
    public bool IncludeIndexedBond { get; init; } = true;

    [FromQuery(Name = "includeTmon")]
    public bool IncludeTmon { get; init; }

    public PortfolioReturnOptions ToOptions() => new()
    {
        From = From,
        To = To,
        IncludeLqdt = IncludeLqdt,
        IncludeIndexedBond = IncludeIndexedBond,
        IncludeTmon = IncludeTmon
    };
}
