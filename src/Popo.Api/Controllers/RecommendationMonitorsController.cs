using Popo.Monitoring.Services;
using Popo.Monitoring.Models;
using Microsoft.AspNetCore.Mvc;

namespace Popo.Api.Controllers;

[ApiController]
[Route("api/recommendation-monitors")]
public sealed class RecommendationMonitorsController(
    RecommendationMonitorsService service,
    RecommendationMonitorReferenceDataService referenceDataService) : ControllerBase
{
    [HttpGet("reference-data")]
    public async Task<ActionResult<RecommendationMonitorReferenceDataResponse>> GetReferenceData(CancellationToken cancellationToken) =>
        Ok(await referenceDataService.GetAsync(cancellationToken));

    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<RecommendationMonitorResponse>>> GetMonitors(CancellationToken cancellationToken)
    {
        var monitors = await service.GetMonitorsAsync(cancellationToken);
        return Ok(monitors.Select(RecommendationMonitorApiMapper.ToResponse).ToArray());
    }

    [HttpGet("{id:int}")]
    public async Task<ActionResult<RecommendationMonitorResponse>> GetMonitor(int id, CancellationToken cancellationToken)
    {
        var monitor = await service.GetMonitorAsync(id, cancellationToken);
        return Ok(RecommendationMonitorApiMapper.ToResponse(monitor));
    }

    [HttpPost]
    public async Task<ActionResult<RecommendationMonitorResponse>> CreateMonitor(
        [FromBody] RecommendationMonitorRequest request,
        CancellationToken cancellationToken)
    {
        var created = await service.CreateMonitorAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetMonitor), new { id = created.Id }, RecommendationMonitorApiMapper.ToResponse(created));
    }

    [HttpPut("{id:int}")]
    public async Task<ActionResult<RecommendationMonitorResponse>> UpdateMonitor(
        int id,
        [FromBody] RecommendationMonitorRequest request,
        CancellationToken cancellationToken)
    {
        var updated = await service.UpdateMonitorAsync(id, request, cancellationToken);
        return Ok(RecommendationMonitorApiMapper.ToResponse(updated));
    }

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> DeleteMonitor(int id, CancellationToken cancellationToken)
    {
        await service.DeleteMonitorAsync(id, cancellationToken);
        return NoContent();
    }

    [HttpPut("{id:int}/active")]
    public async Task<IActionResult> SetActive(
        int id,
        [FromBody] RecommendationMonitorActiveRequest request,
        CancellationToken cancellationToken)
    {
        await service.SetActiveAsync(id, request.IsActive, cancellationToken);
        return NoContent();
    }

    [HttpGet("{id:int}/runs")]
    public async Task<ActionResult<IReadOnlyList<RecommendationMonitorRunResponse>>> GetRuns(
        int id,
        CancellationToken cancellationToken)
    {
        var runs = await service.GetRunsAsync(id, cancellationToken);
        return Ok(runs.Select(RecommendationMonitorApiMapper.ToResponse).ToArray());
    }

    [HttpGet("runs/{runId:long}")]
    public async Task<ActionResult<RecommendationMonitorRunDetailsResponse>> GetRunDetails(
        long runId,
        CancellationToken cancellationToken)
    {
        var details = await service.GetRunDetailsAsync(runId, cancellationToken);
        return Ok(RecommendationMonitorApiMapper.ToResponse(details));
    }

    [HttpGet("exclusions")]
    public async Task<ActionResult<RecommendationMonitorExclusionsResponse>> GetExclusions(CancellationToken cancellationToken)
    {
        return Ok(await service.GetExclusionsAsync(cancellationToken));
    }

    [HttpPut("exclusions")]
    public async Task<IActionResult> UpdateExclusions(
        [FromBody] RecommendationMonitorExclusionsRequest request,
        CancellationToken cancellationToken)
    {
        await service.UpdateExclusionsAsync(request, cancellationToken);
        return NoContent();
    }
}
