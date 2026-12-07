using Popo.Api.Models;
using Popo.Core.Common;
using Popo.Core.Recommendations;
using Popo.Core.Recommendations.Monitoring;

namespace Popo.Api.Services;

public sealed class RecommendationMonitorsService(
    IRecommendationMonitorStore monitorStore,
    IExcludedIssuersStore excludedIssuersStore,
    IExcludedSecurityStore excludedSecurityStore)
{
    public Task<IReadOnlyList<RecommendationMonitor>> GetMonitorsAsync(CancellationToken cancellationToken) =>
        monitorStore.GetMonitorsAsync(cancellationToken);

    public async Task<RecommendationMonitor> GetMonitorAsync(int id, CancellationToken cancellationToken) =>
        await monitorStore.GetMonitorAsync(id, cancellationToken)
        ?? throw new ApplicationResourceNotFoundException("Монитор рекомендаций не найден.");

    public Task<RecommendationMonitor> CreateMonitorAsync(
        RecommendationMonitorRequest request,
        CancellationToken cancellationToken) =>
        monitorStore.SaveMonitorAsync(RecommendationMonitorApiMapper.CreateDomain(request), cancellationToken);

    public async Task<RecommendationMonitor> UpdateMonitorAsync(
        int id,
        RecommendationMonitorRequest request,
        CancellationToken cancellationToken)
    {
        var existing = await monitorStore.GetMonitorAsync(id, cancellationToken);
        if (existing is null || existing.IsDeleted)
            throw new ApplicationResourceNotFoundException("Активный монитор рекомендаций не найден.");

        return await monitorStore.SaveMonitorAsync(
            RecommendationMonitorApiMapper.CreateDomain(request, id, existing.IsActive),
            cancellationToken);
    }

    public async Task DeleteMonitorAsync(int id, CancellationToken cancellationToken)
    {
        if (!await monitorStore.DeleteMonitorAsync(id, cancellationToken))
            throw new ApplicationResourceNotFoundException("Монитор рекомендаций не найден.");
    }

    public async Task SetActiveAsync(int id, bool isActive, CancellationToken cancellationToken)
    {
        if (!await monitorStore.SetActiveAsync(id, isActive, cancellationToken))
            throw new ApplicationResourceNotFoundException("Активный монитор рекомендаций не найден.");
    }

    public async Task<IReadOnlyList<RecommendationMonitorRun>> GetRunsAsync(
        int id,
        CancellationToken cancellationToken)
    {
        _ = await GetMonitorAsync(id, cancellationToken);
        return await monitorStore.GetRunsAsync(id, cancellationToken);
    }

    public async Task<RecommendationMonitorRunDetails> GetRunDetailsAsync(
        long runId,
        CancellationToken cancellationToken)
    {
        return await monitorStore.GetRunDetailsAsync(runId, cancellationToken)
            ?? throw new ApplicationResourceNotFoundException("Запуск монитора рекомендаций не найден.");
    }

    public async Task<RecommendationMonitorExclusionsResponse> GetExclusionsAsync(CancellationToken cancellationToken)
    {
        var issuerIds = await excludedIssuersStore.GetAsync(cancellationToken);
        var securityIds = await excludedSecurityStore.GetAsync(cancellationToken);
        return new RecommendationMonitorExclusionsResponse(issuerIds, securityIds);
    }

    public async Task UpdateExclusionsAsync(
        RecommendationMonitorExclusionsRequest request,
        CancellationToken cancellationToken)
    {
        await excludedIssuersStore.SaveAsync(request.IssuerIds, cancellationToken);
        await excludedSecurityStore.SaveAsync(request.SecurityIds, cancellationToken);
    }
}
