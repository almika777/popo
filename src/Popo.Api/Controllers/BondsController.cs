using Microsoft.AspNetCore.Mvc;
using Popo.Api.Models;
using Popo.MarketData.Bonds;

namespace Popo.Api.Controllers;

[ApiController]
[Route("api/bonds")]
public sealed class BondsController(IBondsService bondsService) : ControllerBase
{
    [HttpGet("search")]
    public async Task<ActionResult<IReadOnlyList<BondSearchResult>>> Search(
        [FromQuery] BondSearchRequest request,
        CancellationToken cancellationToken)
        => Ok(await bondsService.SearchAsync(request.Query!, cancellationToken));
}
