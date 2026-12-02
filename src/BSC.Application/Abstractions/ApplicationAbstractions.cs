using BSC.Domain.Evaluation;
using BSC.Domain.Governance;
using BSC.Domain.Organization;
using BSC.Domain.Scorecard;
using BSC.Shared;
using MediatR;

namespace BSC.Application.Abstractions;

public interface ICommand<TResponse> : IRequest<Result<TResponse>>;
public interface ICommand : IRequest<Result>;
public interface IQuery<TResponse> : IRequest<TResponse>;

public interface ICurrentUserContext
{
    bool IsAuthenticated { get; }
    EmployeeId EmployeeId { get; }
    long? OrgUnitId { get; }
    string CostCenterPrefix3 { get; }
    string FullName { get; }
    string Email { get; }
    IReadOnlyList<string> Roles { get; }
    IReadOnlyList<string> Permissions { get; }
    string DashboardPersona { get; }
    bool HasUnrestrictedEnterpriseScope { get; }
    bool IsInRole(string role);
    bool HasPermission(string permission);
    bool HasAnyPermission(params string[] permissions);
}

public interface IRequirePermission
{
    string RequiredPermission { get; }
}

public interface IRequireAnyPermission
{
    IReadOnlyList<string> RequiredPermissions { get; }
}

public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken ct = default);
}

/// <summary>Resolved tenant for the current request (shared-database multi-tenancy).</summary>
/// <summary>Business-metric facade for application handlers (OTel counters in Infrastructure).</summary>
public interface IMetricsCollector
{
    void ApprovalSubmitted(BSC.Domain.Governance.ApprovalSubjectType subjectType, int levels);
    void ApprovalCompleted(BSC.Domain.Governance.ApprovalSubjectType subjectType, string outcome);
    void KpiRecordSubmitted(long orgUnitId);
    void CheckInSubmitted(BSC.Domain.ContinuousReview.CheckInMood mood);
    void OfflineSynced(int count);
    void BulkTargetsAssigned(int kpis);
    void ApprovalLevelWaited(long hours);
}

public interface ITenantContext
{
    long? TenantId { get; }
    string? TenantCode { get; }
    bool IsResolved { get; }
}

public interface IOrgScopeAccessService
{
    Task<IReadOnlySet<long>?> GetAccessibleOrgUnitIdsAsync(CancellationToken ct = default);
    Task<bool> CanAccessOrgUnitAsync(long orgUnitId, CancellationToken ct = default);
    Task<bool> CanAccessEmployeeAsync(string? employeeId, CancellationToken ct = default);
}

public interface IRealtimeNotificationPublisher
{
    Task PublishDashboardRefreshAsync(string scopeChannel, object payload, CancellationToken ct = default);
    Task PublishEmployeeNotificationAsync(string employeeId, NotificationMessage notification, CancellationToken ct = default);
}

public interface IBackgroundJobScheduler
{
    void EnqueueScorecardAggregation(long orgUnitId, long reportingPeriodId);
    void EnqueueEvaluationReminder(long cycleId);
}

public interface IBscReadRepository
{
    Task<IReadOnlyList<OrgUnit>> GetOrgUnitsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<Employee>> GetEmployeesAsync(CancellationToken ct = default);
    Task<IReadOnlyList<StrategicObjective>> GetObjectivesAsync(long? orgUnitId, PerspectiveKind? perspective, CancellationToken ct = default);
    Task<IReadOnlyList<ObjectiveCascadeLink>> GetCascadeLinksAsync(CancellationToken ct = default);
    Task<IReadOnlyList<KpiDefinition>> GetKpisAsync(long? orgUnitId, long? objectiveId, CancellationToken ct = default);
    Task<IReadOnlyList<KpiPerformanceRecord>> GetKpiRecordsAsync(long? kpiId, long? reportingPeriodId, long? orgUnitId, CancellationToken ct = default);
    Task<IReadOnlyList<ReportingPeriod>> GetReportingPeriodsAsync(CancellationToken ct = default);
    Task<IReadOnlyList<KpiInitiative>> GetInitiativesAsync(long? objectiveId, CancellationToken ct = default);
    Task<IReadOnlyList<PerformanceEvaluation>> GetEvaluationsAsync(string? employeeId, long? reportingPeriodId, CancellationToken ct = default);
    Task<IReadOnlyList<ActingDelegationWindow>> GetActiveDelegationsAsync(string employeeId, DateTime utcNow, CancellationToken ct = default);
}

public interface IBscWriteRepository
{
    Task<KpiDefinition?> FindKpiAsync(long kpiId, CancellationToken ct = default);
    Task<KpiPerformanceRecord?> FindKpiRecordAsync(long recordId, CancellationToken ct = default);
    Task<StrategicObjective?> FindObjectiveAsync(long objectiveId, CancellationToken ct = default);
    Task<Feedback360Cycle?> FindFeedback360CycleAsync(long cycleId, CancellationToken ct = default);
    Task AddKpiRecordAsync(KpiPerformanceRecord record, CancellationToken ct = default);
    Task AddCascadeLinkAsync(ObjectiveCascadeLink link, CancellationToken ct = default);
    Task AddFeedback360CycleAsync(Feedback360Cycle cycle, CancellationToken ct = default);
}
