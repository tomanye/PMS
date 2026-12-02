using BSC.Application.Analytics;
using BSC.Application.Cascading;
using BSC.Application.KPI;
using BSC.Application.Scorecard;
using BSC.Domain.Analytics;
using BSC.Domain.Governance;
using BSC.Domain.Scorecard;
using BSC.Shared;
using Microsoft.EntityFrameworkCore;

namespace BSC.Infrastructure.Persistence;

public sealed class EnterpriseScorecardRepositories(BscDbContext db) :
    IStrategyMapAndObjectiveRepository,
    ICascadeLinkWriteRepository,
    IKpiCrudRepository,
    IInitiativeAndRiskRepository,
    IEnterpriseReportingRepository
{
    public async Task<PagedResult<StrategyMap>> SearchStrategyMapsAsync(
        ListQueryRequest query,
        long? orgUnitId,
        CancellationToken ct = default,
        IReadOnlyCollection<long>? allowedOrgUnitIds = null)
    {
        var q = db.StrategyMaps.AsNoTracking()
            .Include(m => m.Objectives)
            .Include(m => m.CauseEffectLinks)
            .Where(m => query.IncludeArchived ? m.Status != RecordStatus.Deleted : m.Status == RecordStatus.Active);

        if (allowedOrgUnitIds is not null) q = q.Where(m => allowedOrgUnitIds.Contains(m.OrgUnitId));
        if (orgUnitId.HasValue) q = q.Where(m => m.OrgUnitId == orgUnitId.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            q = q.Where(m => m.Title.Contains(term) || m.MapCode.Contains(term) || m.PrimaryTheme.Contains(term));
        }

        q = (query.SortBy?.ToLowerInvariant(), query.SortDescending) switch
        {
            ("code", true) => q.OrderByDescending(m => m.MapCode),
            ("code", false) => q.OrderBy(m => m.MapCode),
            ("title", true) => q.OrderByDescending(m => m.Title),
            ("title", false) => q.OrderBy(m => m.Title),
            _ => query.SortDescending ? q.OrderByDescending(m => m.Id) : q.OrderBy(m => m.HierarchyLevel).ThenBy(m => m.Title)
        };

        var total = await q.CountAsync(ct);
        var items = await q.Skip((query.NormalizedPage - 1) * query.NormalizedPageSize)
                           .Take(query.NormalizedPageSize)
                           .ToListAsync(ct);
        return new PagedResult<StrategyMap>(items, total, query.NormalizedPage, query.NormalizedPageSize);
    }

    public Task<StrategyMap?> FindStrategyMapWithDetailsAsync(long id, CancellationToken ct = default) =>
        db.StrategyMaps
            .Include(m => m.Themes)
            .Include(m => m.Objectives)
            .Include(m => m.CauseEffectLinks)
            .FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task AddStrategyMapAsync(StrategyMap map, CancellationToken ct = default) =>
        await db.StrategyMaps.AddAsync(map, ct);

    public Task<int> CountMapObjectivesAsync(long strategyMapId, CancellationToken ct = default) =>
        db.StrategicObjectives.CountAsync(o => o.StrategyMapId == strategyMapId, ct);

    public void RemoveStrategyMap(StrategyMap map) =>
        db.StrategyMaps.Remove(map);

    public async Task<PagedResult<StrategicObjective>> SearchObjectivesAsync(
        ListQueryRequest query,
        long? orgUnitId,
        PerspectiveKind? perspective,
        long? strategyMapId,
        CancellationToken ct = default,
        IReadOnlyCollection<long>? allowedOrgUnitIds = null)
    {
        var q = db.StrategicObjectives.AsNoTracking()
            .Where(o => query.IncludeArchived ? o.Status != RecordStatus.Deleted : o.Status == RecordStatus.Active);

        if (allowedOrgUnitIds is not null) q = q.Where(o => allowedOrgUnitIds.Contains(o.OrgUnitId));
        if (orgUnitId.HasValue) q = q.Where(o => o.OrgUnitId == orgUnitId.Value);
        if (perspective.HasValue) q = q.Where(o => o.Perspective == perspective.Value);
        if (strategyMapId.HasValue) q = q.Where(o => o.StrategyMapId == strategyMapId.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            q = q.Where(o => o.Code.Contains(term) || o.Title.Contains(term) || (o.Description != null && o.Description.Contains(term)));
        }

        q = (query.SortBy?.ToLowerInvariant(), query.SortDescending) switch
        {
            ("code", true) => q.OrderByDescending(o => o.Code),
            ("code", false) => q.OrderBy(o => o.Code),
            ("weight", true) => q.OrderByDescending(o => o.WeightPercent),
            ("weight", false) => q.OrderBy(o => o.WeightPercent),
            ("perspective", true) => q.OrderByDescending(o => o.Perspective),
            _ => q.OrderBy(o => o.Perspective).ThenBy(o => o.HierarchyLevel).ThenBy(o => o.Code)
        };

        var total = await q.CountAsync(ct);
        var items = await q.Skip((query.NormalizedPage - 1) * query.NormalizedPageSize)
                           .Take(query.NormalizedPageSize)
                           .ToListAsync(ct);
        return new PagedResult<StrategicObjective>(items, total, query.NormalizedPage, query.NormalizedPageSize);
    }

    public Task<StrategicObjective?> FindObjectiveAsync(long id, CancellationToken ct = default) =>
        db.StrategicObjectives.FirstOrDefaultAsync(o => o.Id == id, ct);

    public async Task AddObjectiveAsync(StrategicObjective objective, CancellationToken ct = default) =>
        await db.StrategicObjectives.AddAsync(objective, ct);

    public async Task<(int Kpis, int Initiatives, int Risks, int CascadeLinks)> CountObjectiveDependentsAsync(long objectiveId, CancellationToken ct = default)
    {
        var kpis = await db.KpiDefinitions.CountAsync(k => k.ObjectiveId == objectiveId, ct);
        var initiatives = await db.Initiatives.CountAsync(i => i.ObjectiveId == objectiveId, ct);
        var risks = await db.RisksAndIssues.CountAsync(r => r.ObjectiveId == objectiveId, ct);
        var links = await db.ObjectiveCascadeLinks.CountAsync(l => l.ParentObjectiveId == objectiveId || l.ChildObjectiveId == objectiveId, ct);
        return (kpis, initiatives, risks, links);
    }

    public void RemoveObjective(StrategicObjective objective)
    {
        var causeLinks = db.StrategyMapCauseLinks
            .Where(l => l.FromObjectiveId == objective.Id || l.ToObjectiveId == objective.Id)
            .ToList();
        if (causeLinks.Count > 0)
            db.StrategyMapCauseLinks.RemoveRange(causeLinks);
        db.StrategicObjectives.Remove(objective);
    }

    public async Task<IReadOnlyList<AuditLogEntry>> GetAuditHistoryAsync(string entityName, long entityId, CancellationToken ct = default)
    {
        var key = entityId.ToString();
        return await db.AuditLogs.AsNoTracking()
            .Where(a => a.EntityName == entityName && a.EntityKey == key)
            .OrderByDescending(a => a.OccurredAtUtc)
            .Take(50)
            .ToListAsync(ct);
    }

    // --- ICascadeLinkWriteRepository ---
    public Task<ObjectiveCascadeLink?> FindCascadeLinkAsync(long linkId, CancellationToken ct = default) =>
        db.ObjectiveCascadeLinks.FirstOrDefaultAsync(l => l.Id == linkId, ct);

    public async Task AddKpiAsync(KpiDefinition kpi, CancellationToken ct = default) =>
        await db.KpiDefinitions.AddAsync(kpi, ct);

    // --- IKpiCrudRepository ---
    public async Task<PagedResult<KpiDefinition>> SearchAsync(
        ListQueryRequest query,
        long? orgUnitId,
        long? objectiveId,
        CancellationToken ct = default,
        IReadOnlyCollection<long>? allowedOrgUnitIds = null)
    {
        var q = db.KpiDefinitions.AsNoTracking()
            .Where(k => query.IncludeArchived ? k.Status != RecordStatus.Deleted : k.Status == RecordStatus.Active);

        if (allowedOrgUnitIds is not null) q = q.Where(k => allowedOrgUnitIds.Contains(k.OrgUnitId));
        if (orgUnitId.HasValue) q = q.Where(k => k.OrgUnitId == orgUnitId.Value);
        if (objectiveId.HasValue) q = q.Where(k => k.ObjectiveId == objectiveId.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            q = q.Where(k => k.Code.Contains(term) || k.Name.Contains(term) || (k.OwnerEmployeeId != null && k.OwnerEmployeeId.Contains(term)));
        }

        q = (query.SortBy?.ToLowerInvariant(), query.SortDescending) switch
        {
            ("code", true) => q.OrderByDescending(k => k.Code),
            ("code", false) => q.OrderBy(k => k.Code),
            ("weight", true) => q.OrderByDescending(k => k.WeightPercent),
            ("weight", false) => q.OrderBy(k => k.WeightPercent),
            _ => q.OrderBy(k => k.HierarchyLevel).ThenBy(k => k.Code)
        };

        var total = await q.CountAsync(ct);
        var items = await q.Skip((query.NormalizedPage - 1) * query.NormalizedPageSize)
                           .Take(query.NormalizedPageSize)
                           .ToListAsync(ct);
        return new PagedResult<KpiDefinition>(items, total, query.NormalizedPage, query.NormalizedPageSize);
    }

    public Task<KpiDefinition?> FindAsync(long kpiId, CancellationToken ct = default) =>
        db.KpiDefinitions.FirstOrDefaultAsync(k => k.Id == kpiId, ct);

    public async Task AddAsync(KpiDefinition kpi, CancellationToken ct = default) =>
        await db.KpiDefinitions.AddAsync(kpi, ct);

    public async Task<(int ChildKpis, int Records)> CountKpiDependentsAsync(long kpiId, CancellationToken ct = default)
    {
        var children = await db.KpiDefinitions.CountAsync(k => k.ParentKpiId == kpiId, ct);
        var records = await db.KpiPerformanceRecords.CountAsync(r => r.KpiDefinitionId == kpiId, ct);
        return (children, records);
    }

    public async Task RemoveKpiAsync(KpiDefinition kpi, CancellationToken ct = default)
    {
        var quarterlyTargets = await db.KpiQuarterlyTargets.Where(q => q.KpiDefinitionId == kpi.Id).ToListAsync(ct);
        if (quarterlyTargets.Count > 0)
            db.KpiQuarterlyTargets.RemoveRange(quarterlyTargets);

        var versions = await db.KpiDefinitionVersions.Where(v => v.KpiDefinitionId == kpi.Id).ToListAsync(ct);
        if (versions.Count > 0)
            db.KpiDefinitionVersions.RemoveRange(versions);

        db.KpiDefinitions.Remove(kpi);
    }

    public Task<KpiPerformanceRecord?> FindRecordAsync(long recordId, CancellationToken ct = default) =>
        db.KpiPerformanceRecords.FirstOrDefaultAsync(r => r.Id == recordId, ct);

    public void RemoveRecord(KpiPerformanceRecord record) =>
        db.KpiPerformanceRecords.Remove(record);

    public async Task AddEvidenceAsync(EvidenceDocument doc, CancellationToken ct = default) =>
        await db.EvidenceDocuments.AddAsync(doc, ct);

    public async Task<IReadOnlyList<EvidenceDocument>> ListEvidenceForRecordAsync(long recordId, CancellationToken ct = default) =>
        await db.EvidenceDocuments.AsNoTracking()
            .Where(d => d.KpiPerformanceRecordId == recordId && d.Status == RecordStatus.Active)
            .OrderByDescending(d => d.CreationDateUtc)
            .ToListAsync(ct);

    public Task<IReadOnlyList<AuditLogEntry>> GetAuditHistoryAsync(long kpiId, CancellationToken ct = default) =>
        GetAuditHistoryAsync(nameof(KpiDefinition), kpiId, ct);

    // --- IInitiativeAndRiskRepository ---
    public async Task<PagedResult<KpiInitiative>> SearchInitiativesAsync(
        ListQueryRequest query,
        long? objectiveId,
        CancellationToken ct = default,
        IReadOnlyCollection<long>? allowedOrgUnitIds = null)
    {
        var q = db.Initiatives.AsNoTracking()
            .Include(i => i.ActionPlans)
            .Where(i => query.IncludeArchived ? i.Status != RecordStatus.Deleted : i.Status == RecordStatus.Active);

        if (allowedOrgUnitIds is not null)
        {
            q = q.Where(i =>
                (i.ResponsibleOrgUnitId.HasValue && allowedOrgUnitIds.Contains(i.ResponsibleOrgUnitId.Value)) ||
                db.StrategicObjectives.Any(o => o.Id == i.ObjectiveId && allowedOrgUnitIds.Contains(o.OrgUnitId)));
        }
        if (objectiveId.HasValue) q = q.Where(i => i.ObjectiveId == objectiveId.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            q = q.Where(i => i.Code.Contains(term) || i.Title.Contains(term));
        }

        q = query.SortDescending ? q.OrderByDescending(i => i.DueDate) : q.OrderBy(i => i.DueDate);
        var total = await q.CountAsync(ct);
        var items = await q.Skip((query.NormalizedPage - 1) * query.NormalizedPageSize)
                           .Take(query.NormalizedPageSize)
                           .ToListAsync(ct);
        return new PagedResult<KpiInitiative>(items, total, query.NormalizedPage, query.NormalizedPageSize);
    }

    public Task<KpiInitiative?> FindInitiativeAsync(long id, CancellationToken ct = default) =>
        db.Initiatives.Include(i => i.ActionPlans).FirstOrDefaultAsync(i => i.Id == id, ct);

    public async Task AddInitiativeAsync(KpiInitiative initiative, CancellationToken ct = default) =>
        await db.Initiatives.AddAsync(initiative, ct);

    public void RemoveInitiative(KpiInitiative initiative) =>
        db.Initiatives.Remove(initiative);

    public async Task AddActionPlanAsync(ActionPlanItem item, CancellationToken ct = default) =>
        await db.ActionPlanItems.AddAsync(item, ct);

    public Task<ActionPlanItem?> FindActionPlanAsync(long id, CancellationToken ct = default) =>
        db.ActionPlanItems.FirstOrDefaultAsync(a => a.Id == id, ct);

    public void RemoveActionPlan(ActionPlanItem item) =>
        db.ActionPlanItems.Remove(item);

    public async Task<PagedResult<RiskIssue>> SearchRisksAsync(
        ListQueryRequest query,
        long? objectiveId,
        CancellationToken ct = default,
        IReadOnlyCollection<long>? allowedOrgUnitIds = null)
    {
        var q = db.RisksAndIssues.AsNoTracking()
            .Where(r => query.IncludeArchived ? r.Status != RecordStatus.Deleted : r.Status == RecordStatus.Active);

        if (allowedOrgUnitIds is not null)
        {
            q = q.Where(r => db.StrategicObjectives.Any(o => o.Id == r.ObjectiveId && allowedOrgUnitIds.Contains(o.OrgUnitId)));
        }
        if (objectiveId.HasValue) q = q.Where(r => r.ObjectiveId == objectiveId.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim();
            q = q.Where(r => r.Title.Contains(term) || (r.MitigationPlan != null && r.MitigationPlan.Contains(term)));
        }

        q = query.SortDescending ? q.OrderByDescending(r => r.Severity) : q.OrderByDescending(r => r.Severity).ThenBy(r => r.RiskStatus);
        var total = await q.CountAsync(ct);
        var items = await q.Skip((query.NormalizedPage - 1) * query.NormalizedPageSize)
                           .Take(query.NormalizedPageSize)
                           .ToListAsync(ct);
        return new PagedResult<RiskIssue>(items, total, query.NormalizedPage, query.NormalizedPageSize);
    }

    public Task<RiskIssue?> FindRiskAsync(long id, CancellationToken ct = default) =>
        db.RisksAndIssues.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task AddRiskAsync(RiskIssue risk, CancellationToken ct = default) =>
        await db.RisksAndIssues.AddAsync(risk, ct);

    public void RemoveRisk(RiskIssue risk) =>
        db.RisksAndIssues.Remove(risk);

    // --- IEnterpriseReportingRepository ---
    public async Task<IReadOnlyList<ReportTemplate>> ListTemplatesAsync(string ownerEmployeeId, CancellationToken ct = default) =>
        await db.ReportTemplates.AsNoTracking()
            .Where(t => t.Status == RecordStatus.Active && (t.IsShared || t.OwnerEmployeeId == ownerEmployeeId))
            .OrderByDescending(t => t.CreationDateUtc)
            .ToListAsync(ct);

    public Task<ReportTemplate?> FindTemplateAsync(long id, CancellationToken ct = default) =>
        db.ReportTemplates.FirstOrDefaultAsync(t => t.Id == id, ct);

    public async Task AddTemplateAsync(ReportTemplate template, CancellationToken ct = default) =>
        await db.ReportTemplates.AddAsync(template, ct);

    public async Task<IReadOnlyList<ScheduledReportSubscription>> ListSchedulesAsync(CancellationToken ct = default) =>
        await db.ScheduledReports.AsNoTracking()
            .Where(s => s.Status == RecordStatus.Active && s.IsEnabled)
            .OrderBy(s => s.Id)
            .ToListAsync(ct);

    public async Task AddScheduleAsync(ScheduledReportSubscription sub, CancellationToken ct = default) =>
        await db.ScheduledReports.AddAsync(sub, ct);
}
