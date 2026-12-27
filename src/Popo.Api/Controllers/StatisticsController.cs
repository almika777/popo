using Microsoft.AspNetCore.Mvc;
using Popo.Api.Models;
using Popo.MarketData.Statistics;

namespace Popo.Api.Controllers;

[ApiController]
[Route("api/statistics")]
public sealed class StatisticsController(BondsStatisticsService statisticsService) : ControllerBase
{
    [HttpGet("bonds/daily-movers")]
    [ProducesResponseType<BondDailyStatisticsResult>(StatusCodes.Status200OK)]
    public async Task<ActionResult<BondDailyStatisticsResult>> GetDailyBondMovers(
        [FromQuery] BondDailyStatisticsRequest request,
        CancellationToken cancellationToken) =>
        Ok(await statisticsService.GetDailyStatisticsAsync(new BondDailyStatisticsQuery(
            request.Date, request.MinimumTrades, request.MinimumTurnoverRub, request.IssuerCategory), cancellationToken));
}
