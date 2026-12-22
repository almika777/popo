using Popo.Recommendations.Services;
using Popo.Recommendations.Models;
using Microsoft.AspNetCore.Mvc;
using Popo.Recommendations;

namespace Popo.Api.Controllers;

[ApiController]
[Route("api/recommendations")]
public sealed class CashRecommendationsController(
    ICashRecommendationService cashRecommendationService,
    CashRecommendationsPageService pageService,
    CashRecommendationSettingsService settingsService) : ControllerBase
{
    [HttpPut("cash/excluded-issuers")]
    public async Task<IActionResult> UpdateExcludedIssuers([FromBody] UpdateExcludedIssuersRequest request, CancellationToken cancellationToken)
    {
        await settingsService.UpdateExcludedIssuersAsync(request.IssuerIds, cancellationToken);
        return NoContent();
    }
    [HttpGet("cash/page")]
    public async Task<ActionResult<CashRecommendationsPageResponse>> GetPage(
        CancellationToken cancellationToken) =>
        Ok(await pageService.GetAsync(cancellationToken));

    [HttpGet("cash/presets")]
    public async Task<ActionResult<IReadOnlyList<InvestmentStrategyPresetResponse>>> GetPresets(
        CancellationToken cancellationToken)
    {
        var presets = await settingsService.GetPresetsAsync(cancellationToken);
        return Ok(presets.Select(CashInvestmentRecommendationApiMapper.ToResponse));
    }

    [HttpPost("cash/presets")]
    public async Task<ActionResult<InvestmentStrategyPresetResponse>> CreatePreset(
        [FromBody] InvestmentStrategyPresetRequest request, CancellationToken cancellationToken)
    {
        var preset = await settingsService.CreatePresetAsync(request, cancellationToken);
        return Ok(CashInvestmentRecommendationApiMapper.ToResponse(preset));
    }

    [HttpPut("cash/presets/{id:int}")]
    public async Task<ActionResult<InvestmentStrategyPresetResponse>> UpdatePreset(int id,
        [FromBody] InvestmentStrategyPresetRequest request, CancellationToken cancellationToken)
    {
        var preset = await settingsService.UpdatePresetAsync(id, request, cancellationToken);
        return Ok(CashInvestmentRecommendationApiMapper.ToResponse(preset));
    }

    [HttpDelete("cash/presets/{id:int}")]
    public async Task<IActionResult> DeletePreset(int id, CancellationToken cancellationToken)
    {
        await settingsService.DeletePresetAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPost("cash/recalculate")]
    public async Task<ActionResult<CashRecommendationResponse>> Recalculate(
        [FromQuery] int presetId,
        CancellationToken cancellationToken)
    {
        var result = await cashRecommendationService.GetRecommendations(presetId, cancellationToken);
        return Ok(CashRecommendationApiMapper.ToResponse(result));
    }
}
