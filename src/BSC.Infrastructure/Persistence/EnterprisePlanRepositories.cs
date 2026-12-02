using BSC.Application.Cascading;
using BSC.Application.Scorecard;
using BSC.Domain.Scorecard;
using BSC.Shared;
using Microsoft.EntityFrameworkCore;

namespace BSC.Infrastructure.Persistence;

public sealed class EnterprisePlanRepositories(BscDbContext db) : IEnterprisePlanRepository, IDesignerWriteRepository
{
    public async Task<IReadOnlyList<PerspectiveWeightConfig>> GetPerspectiveWeightsAsync(
        long strategyMapId,
        long? orgUnitId = null,
        CancellationToken ct = default) =>
        await db.PerspectiveWeights
            .Where(x => x.StrategyMapId == strategyMapId && x.OrgUnitId == orgUnitId && x.Status == RecordStatus.Active)
            .OrderBy(x => x.Perspective)
            .ToListAsync(ct);

    public async Task UpsertPerspectiveWeightsAsync(IEnumerable<PerspectiveWeightConfig> configs, CancellationToken ct = default)
    {
        foreach (var cfg in configs)
        {
            if (cfg.Id == 0)
                await db.PerspectiveWeights.AddAsync(cfg, ct);
        }
    }

    public async Task<IReadOnlyList<PlanningCycle>> GetPlanningCyclesAsync(CancellationToken ct = default) =>
        await db.PlanningCycles.AsNoTracking()
            .Include(x => x.VersionSnapshots)
            .Where(x => x.Status == RecordStatus.Active)
            .OrderByDescending(x => x.StartDate)
            .ToListAsync(ct);

    public Task<PlanningCycle?> FindPlanningCycleAsync(long id, CancellationToken ct = default) =>
        db.PlanningCycles.Include(x => x.VersionSnapshots).FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task AddPlanningCycleAsync(PlanningCycle cycle, CancellationToken ct = default) =>
        await db.PlanningCycles.AddAsync(cycle, ct);

    public Task<KpiQuarterlyTarget?> FindQuarterlyTargetAsync(long kpiId, string planYearLabel, CancellationToken ct = default) =>
        db.KpiQuarterlyTargets.FirstOrDefaultAsync(x => x.KpiDefinitionId == kpiId && x.PlanYearLabel == planYearLabel, ct);

    public async Task<IReadOnlyList<KpiQuarterlyTarget>> ListQuarterlyTargetsAsync(long? kpiId = null, string? planYearLabel = null, CancellationToken ct = default) =>
        await db.KpiQuarterlyTargets.AsNoTracking()
            .Where(x => x.Status == RecordStatus.Active &&
                        (!kpiId.HasValue || x.KpiDefinitionId == kpiId.Value) &&
                        (string.IsNullOrWhiteSpace(planYearLabel) || x.PlanYearLabel == planYearLabel))
            .ToListAsync(ct);

    public async Task AddQuarterlyTargetAsync(KpiQuarterlyTarget target, CancellationToken ct = default) =>
        await db.KpiQuarterlyTargets.AddAsync(target, ct);

    public async Task AddKpiVersionAsync(KpiDefinitionVersion version, CancellationToken ct = default) =>
        await db.KpiDefinitionVersions.AddAsync(version, ct);

    public async Task<IReadOnlyList<KpiDefinitionVersion>> ListKpiVersionsAsync(long kpiId, CancellationToken ct = default) =>
        await db.KpiDefinitionVersions.AsNoTracking()
            .Where(x => x.KpiDefinitionId == kpiId)
            .OrderByDescending(x => x.VersionNumber)
            .ToListAsync(ct);

    public async Task AddImportBatchAsync(PlanImportBatch batch, CancellationToken ct = default) =>
        await db.PlanImportBatches.AddAsync(batch, ct);

    public async Task<IReadOnlyList<PlanImportBatch>> ListImportBatchesAsync(CancellationToken ct = default) =>
        await db.PlanImportBatches.AsNoTracking()
            .Include(x => x.Rows)
            .OrderByDescending(x => x.CreationDateUtc)
            .Take(20)
            .ToListAsync(ct);

    public async Task AddInitiativeAsync(KpiInitiative initiative, CancellationToken ct = default) =>
        await db.Initiatives.AddAsync(initiative, ct);

    public Task<KpiInitiative?> FindInitiativeAsync(long id, CancellationToken ct = default) =>
        db.Initiatives.FirstOrDefaultAsync(x => x.Id == id, ct);

    public async Task RemoveCascadeLinksForChildAsync(long childObjectiveId, CancellationToken ct = default)
    {
        var existing = await db.ObjectiveCascadeLinks.Where(l => l.ChildObjectiveId == childObjectiveId).ToListAsync(ct);
        db.ObjectiveCascadeLinks.RemoveRange(existing);
    }

    public async Task RemoveCascadeLinkAsync(long linkId, CancellationToken ct = default)
    {
        var link = await db.ObjectiveCascadeLinks.FirstOrDefaultAsync(l => l.Id == linkId, ct);
        if (link is not null) db.ObjectiveCascadeLinks.Remove(link);
    }
}
