using BSC.Application.Abstractions;
using BSC.Domain.Evaluation;
using BSC.Domain.Organization;
using BSC.Domain.Scorecard;
using BSC.Shared;
using Microsoft.EntityFrameworkCore;

namespace BSC.Infrastructure.Persistence;

public sealed class BscRepositories(BscDbContext db) : IBscReadRepository, IBscWriteRepository
{
    public async Task<IReadOnlyList<OrgUnit>> GetOrgUnitsAsync(CancellationToken ct = default) =>
        await db.OrgUnits.AsNoTracking().Where(x => x.Status == RecordStatus.Active).OrderBy(x => x.HierarchyLevel).ThenBy(x => x.Name).ToListAsync(ct);

    public async Task<IReadOnlyList<Employee>> GetEmployeesAsync(CancellationToken ct = default) =>
        await db.Employees.AsNoTracking().Where(x => x.Status == RecordStatus.Active).OrderBy(x => x.FullName).ToListAsync(ct);

    public async Task<IReadOnlyList<StrategicObjective>> GetObjectivesAsync(long? orgUnitId, PerspectiveKind? perspective, CancellationToken ct = default) =>
        await db.StrategicObjectives.AsNoTracking()
            .Where(x => x.Status == RecordStatus.Active &&
                        (!orgUnitId.HasValue || x.OrgUnitId == orgUnitId.Value) &&
                        (!perspective.HasValue || x.Perspective == perspective.Value))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ObjectiveCascadeLink>> GetCascadeLinksAsync(CancellationToken ct = default) =>
        await db.ObjectiveCascadeLinks.AsNoTracking().Where(x => x.Status == RecordStatus.Active).ToListAsync(ct);

    public async Task<IReadOnlyList<KpiDefinition>> GetKpisAsync(long? orgUnitId, long? objectiveId, CancellationToken ct = default) =>
        await db.KpiDefinitions.AsNoTracking()
            .Where(x => x.Status == RecordStatus.Active &&
                        (!orgUnitId.HasValue || x.OrgUnitId == orgUnitId.Value) &&
                        (!objectiveId.HasValue || x.ObjectiveId == objectiveId.Value))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<KpiPerformanceRecord>> GetKpiRecordsAsync(long? kpiId, long? reportingPeriodId, long? orgUnitId, CancellationToken ct = default) =>
        await db.KpiPerformanceRecords.AsNoTracking()
            .Where(x => x.Status == RecordStatus.Active &&
                        (!kpiId.HasValue || x.KpiDefinitionId == kpiId.Value) &&
                        (!reportingPeriodId.HasValue || x.ReportingPeriodId == reportingPeriodId.Value) &&
                        (!orgUnitId.HasValue || x.OrgUnitId == orgUnitId.Value))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ReportingPeriod>> GetReportingPeriodsAsync(CancellationToken ct = default) =>
        await db.ReportingPeriods.AsNoTracking().Where(x => x.Status == RecordStatus.Active).OrderBy(x => x.StartDate).ToListAsync(ct);

    public async Task<IReadOnlyList<KpiInitiative>> GetInitiativesAsync(long? objectiveId, CancellationToken ct = default) =>
        await db.Initiatives.AsNoTracking()
            .Where(x => x.Status == RecordStatus.Active && (!objectiveId.HasValue || x.ObjectiveId == objectiveId.Value))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<PerformanceEvaluation>> GetEvaluationsAsync(string? employeeId, long? reportingPeriodId, CancellationToken ct = default) =>
        await db.PerformanceEvaluations.AsNoTracking()
            .Where(x => x.Status == RecordStatus.Active &&
                        (string.IsNullOrWhiteSpace(employeeId) || x.EmployeeId == employeeId) &&
                        (!reportingPeriodId.HasValue || x.ReportingPeriodId == reportingPeriodId.Value))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<ActingDelegationWindow>> GetActiveDelegationsAsync(string employeeId, DateTime utcNow, CancellationToken ct = default) =>
        await db.ActingDelegations.AsNoTracking()
            .Where(d => d.DelegateEmployeeId == employeeId && !d.IsRevoked && d.Status == RecordStatus.Active && d.StartUtc <= utcNow && d.EndUtc >= utcNow)
            .ToListAsync(ct);

    public Task<KpiDefinition?> FindKpiAsync(long kpiId, CancellationToken ct = default) =>
        db.KpiDefinitions.FirstOrDefaultAsync(x => x.Id == kpiId, ct);

    public Task<KpiPerformanceRecord?> FindKpiRecordAsync(long recordId, CancellationToken ct = default) =>
        db.KpiPerformanceRecords.FirstOrDefaultAsync(x => x.Id == recordId, ct);

    public Task<StrategicObjective?> FindObjectiveAsync(long objectiveId, CancellationToken ct = default) =>
        db.StrategicObjectives.FirstOrDefaultAsync(x => x.Id == objectiveId, ct);

    public Task<Feedback360Cycle?> FindFeedback360CycleAsync(long cycleId, CancellationToken ct = default) =>
        db.Feedback360Cycles.Include(c => c.Invitations).FirstOrDefaultAsync(c => c.Id == cycleId, ct);

    public async Task AddKpiRecordAsync(KpiPerformanceRecord record, CancellationToken ct = default) =>
        await db.KpiPerformanceRecords.AddAsync(record, ct);

    public async Task AddCascadeLinkAsync(ObjectiveCascadeLink link, CancellationToken ct = default) =>
        await db.ObjectiveCascadeLinks.AddAsync(link, ct);

    public async Task AddFeedback360CycleAsync(Feedback360Cycle cycle, CancellationToken ct = default) =>
        await db.Feedback360Cycles.AddAsync(cycle, ct);
}
