using BSC.Application.Analytics;
using BSC.Application.Experience;
using BSC.Application.Documents;
using BSC.Application.Engagement;
using BSC.Application.Experience;
using BSC.Application.Governance;
using BSC.Application.Organization;
using BSC.Application.Platform;
using BSC.Domain.ContinuousReview;
using BSC.Domain.Evaluation;
using BSC.Domain.Governance;
using BSC.Domain.Organization;
using BSC.Domain.Scorecard;
using BSC.Shared;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace BSC.Infrastructure.Persistence;

// ---------------------------------------------------------------------------
// Branch module repository
// ---------------------------------------------------------------------------

public sealed class BranchRepository(BscDbContext db) : IBranchRepository
{
    public async Task<IReadOnlyList<BranchRegion>> ListRegionsAsync(CancellationToken ct = default) =>
        await db.BranchRegions.AsNoTracking().OrderBy(r => r.Name).ToListAsync(ct);

    public Task<BranchRegion?> FindRegionAsync(long id, CancellationToken ct = default) =>
        db.BranchRegions.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<bool> RegionCodeExistsAsync(string code, CancellationToken ct = default) =>
        await db.BranchRegions.AnyAsync(r => r.Code == code.Trim().ToUpperInvariant(), ct);

    public async Task AddRegionAsync(BranchRegion region, CancellationToken ct = default) =>
        await db.BranchRegions.AddAsync(region, ct);

    public void RemoveRegion(BranchRegion region) => db.BranchRegions.Remove(region);

    public async Task<IReadOnlyList<BranchZone>> ListZonesAsync(long? regionId = null, CancellationToken ct = default)
    {
        var query = db.BranchZones.AsNoTracking().AsQueryable();
        if (regionId.HasValue) query = query.Where(z => z.RegionId == regionId.Value);
        return await query.OrderBy(z => z.Name).ToListAsync(ct);
    }

    public Task<BranchZone?> FindZoneAsync(long id, CancellationToken ct = default) =>
        db.BranchZones.FirstOrDefaultAsync(z => z.Id == id, ct);

    public async Task<bool> ZoneCodeExistsAsync(long regionId, string code, CancellationToken ct = default) =>
        await db.BranchZones.AnyAsync(z => z.RegionId == regionId && z.Code == code.Trim().ToUpperInvariant(), ct);

    public async Task AddZoneAsync(BranchZone zone, CancellationToken ct = default) =>
        await db.BranchZones.AddAsync(zone, ct);

    public void RemoveZone(BranchZone zone) => db.BranchZones.Remove(zone);

    public async Task<PagedResult<Branch>> SearchBranchesAsync(ListQueryRequest query, long? regionId, long? zoneId,
        BranchStatus? status, IReadOnlySet<long>? allowedOrgUnitIds, CancellationToken ct = default)
    {
        var zones = await db.BranchZones.AsNoTracking().ToListAsync(ct);
        var zoneIds = zones
            .Where(z => (!regionId.HasValue || z.RegionId == regionId.Value) && (!zoneId.HasValue || z.Id == zoneId.Value))
            .Select(z => z.Id).ToHashSet();

        var branches = db.Branches.AsNoTracking().AsQueryable();
        if (zoneIds.Count > 0) branches = branches.Where(b => zoneIds.Contains(b.ZoneId));
        if (status.HasValue) branches = branches.Where(b => b.BranchStatus == status.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            branches = branches.Where(b => b.Name.ToLower().Contains(term) || b.BranchCode.ToLower().Contains(term) || (b.City.ToLower().Contains(term)));
        }
        if (allowedOrgUnitIds is not null)
            branches = branches.Where(b => b.OrgUnitId.HasValue && allowedOrgUnitIds.Contains(b.OrgUnitId.Value));

        var ordered = query.SortBy?.ToLowerInvariant() switch
        {
            "code" => query.SortDescending ? branches.OrderByDescending(b => b.BranchCode) : branches.OrderBy(b => b.BranchCode),
            "status" => query.SortDescending ? branches.OrderByDescending(b => b.BranchStatus) : branches.OrderBy(b => b.BranchStatus),
            "city" => query.SortDescending ? branches.OrderByDescending(b => b.City) : branches.OrderBy(b => b.City),
            _ => query.SortDescending ? branches.OrderByDescending(b => b.Name) : branches.OrderBy(b => b.Name)
        };

        var total = await ordered.CountAsync(ct);
        var items = await ordered
            .Skip((query.NormalizedPage - 1) * query.NormalizedPageSize)
            .Take(query.NormalizedPageSize)
            .ToListAsync(ct);
        return new PagedResult<Branch>(items, total, query.NormalizedPage, query.NormalizedPageSize);
    }

    public Task<Branch?> FindBranchAsync(long id, CancellationToken ct = default) =>
        db.Branches.FirstOrDefaultAsync(b => b.Id == id, ct);

    public Task<Branch?> FindBranchByCodeAsync(string code, CancellationToken ct = default) =>
        db.Branches.FirstOrDefaultAsync(b => b.BranchCode == code.Trim().ToUpperInvariant(), ct);

    public async Task<IReadOnlyList<Branch>> ListBranchesForZoneAsync(long zoneId, CancellationToken ct = default) =>
        await db.Branches.AsNoTracking().Where(b => b.ZoneId == zoneId).OrderBy(b => b.Name).ToListAsync(ct);

    public async Task<IReadOnlyList<Branch>> ListAllActiveBranchesAsync(CancellationToken ct = default) =>
        await db.Branches.AsNoTracking().Where(b => b.Status == RecordStatus.Active).OrderBy(b => b.Name).ToListAsync(ct);

    public async Task AddBranchAsync(Branch branch, CancellationToken ct = default) =>
        await db.Branches.AddAsync(branch, ct);

    public void RemoveBranch(Branch branch) => db.Branches.Remove(branch);

    public async Task<IReadOnlyList<KpiDefinition>> ListKpiDefinitionsForOrgUnitsAsync(IReadOnlyCollection<long> orgUnitIds, CancellationToken ct = default) =>
        orgUnitIds.Count == 0
            ? []
            : await db.KpiDefinitions.AsNoTracking()
                .Where(k => k.Status == RecordStatus.Active && orgUnitIds.Contains(k.OrgUnitId))
                .OrderBy(k => k.Code).ToListAsync(ct);

    public Task<KpiQuarterlyTarget?> FindQuarterlyTargetAsync(long kpiDefinitionId, string planYearLabel, CancellationToken ct = default) =>
        db.KpiQuarterlyTargets.FirstOrDefaultAsync(t => t.KpiDefinitionId == kpiDefinitionId && t.PlanYearLabel == planYearLabel, ct);

    public async Task AddQuarterlyTargetAsync(KpiQuarterlyTarget target, CancellationToken ct = default) =>
        await db.KpiQuarterlyTargets.AddAsync(target, ct);

    public async Task<IReadOnlyList<KpiPerformanceRecord>> ListKpiRecordsForPeriodAsync(long reportingPeriodId, CancellationToken ct = default) =>
        await db.KpiPerformanceRecords.AsNoTracking().Where(r => r.ReportingPeriodId == reportingPeriodId).ToListAsync(ct);

    public async Task<IReadOnlyList<KpiDefinition>> ListKpiDefinitionsByIdsAsync(IReadOnlyCollection<long> ids, CancellationToken ct = default) =>
        ids.Count == 0 ? [] : await db.KpiDefinitions.AsNoTracking().Where(k => ids.Contains(k.Id)).ToListAsync(ct);

    public Task<ReportingPeriod?> FindReportingPeriodAsync(long id, CancellationToken ct = default) =>
        db.ReportingPeriods.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task AddKpiDefinitionAsync(KpiDefinition kpi, CancellationToken ct = default) =>
        await db.KpiDefinitions.AddAsync(kpi, ct);
}

// ---------------------------------------------------------------------------
// Approval engine repository
// ---------------------------------------------------------------------------

public sealed class ApprovalRepository(BscDbContext db, ILogger<ApprovalRepository> logger) : IApprovalRepository
{
    public async Task<IReadOnlyList<ApprovalMatrixRule>> ListRulesAsync(bool includeInactive = false, CancellationToken ct = default)
    {
        var query = db.ApprovalMatrixRules.AsNoTracking().AsQueryable();
        if (!includeInactive) query = query.Where(r => r.IsActive);
        return await query.OrderBy(r => r.Priority).ToListAsync(ct);
    }

    public Task<ApprovalMatrixRule?> FindRuleAsync(long id, CancellationToken ct = default) =>
        db.ApprovalMatrixRules.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task AddRuleAsync(ApprovalMatrixRule rule, CancellationToken ct = default) =>
        await db.ApprovalMatrixRules.AddAsync(rule, ct);

    public void RemoveRule(ApprovalMatrixRule rule) => db.ApprovalMatrixRules.Remove(rule);

    public async Task<PagedResult<ApprovalRequest>> SearchRequestsAsync(ListQueryRequest query, ApprovalRequestStatus? status,
        string? approverEmployeeId, long? orgUnitId, CancellationToken ct = default)
    {
        var requests = db.ApprovalRequests.AsNoTracking().AsQueryable();
        if (status.HasValue) requests = requests.Where(r => r.Status == status.Value);
        if (orgUnitId.HasValue) requests = requests.Where(r => r.OrgUnitId == orgUnitId.Value);
        if (!string.IsNullOrWhiteSpace(approverEmployeeId))
        {
            var employeeId = approverEmployeeId.Trim();
            // Inbox: requests where the employee is the submitter or holds a pending task
            // (directly, or via a role the caller's permissions already cover).
            var taskRequestIds = db.ApprovalTasks.AsNoTracking()
                .Where(t => (t.AssigneeEmployeeId == employeeId || t.Status == ApprovalTaskStatus.Pending)
                            && (t.AssigneeEmployeeId == employeeId || t.AssigneeEmployeeId == null))
                .Select(t => t.ApprovalRequestId);
            requests = requests.Where(r => r.SubmittedBy == employeeId || taskRequestIds.Contains(r.Id));
        }
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            requests = requests.Where(r => r.SubjectLabel.ToLower().Contains(term));
        }
        var ordered = query.SortDescending ? requests.OrderByDescending(r => r.SubmittedAtUtc) : requests.OrderBy(r => r.SubmittedAtUtc);
        var total = await ordered.CountAsync(ct);
        var items = await ordered.Skip((query.NormalizedPage - 1) * query.NormalizedPageSize)
            .Take(query.NormalizedPageSize).ToListAsync(ct);
        return new PagedResult<ApprovalRequest>(items, total, query.NormalizedPage, query.NormalizedPageSize);
    }

    public Task<ApprovalRequest?> FindRequestAsync(long id, CancellationToken ct = default) =>
        db.ApprovalRequests.Include(r => r.Tasks).FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task<ApprovalRequest?> FindActiveRequestForSubjectAsync(ApprovalSubjectType subjectType, long subjectEntityId, CancellationToken ct = default) =>
        await db.ApprovalRequests.FirstOrDefaultAsync(r => r.SubjectType == subjectType && r.SubjectEntityId == subjectEntityId
            && (r.Status == ApprovalRequestStatus.Pending || r.Status == ApprovalRequestStatus.Escalated), ct);

    public async Task AddRequestAsync(ApprovalRequest request, CancellationToken ct = default)
    {
        await db.ApprovalRequests.AddAsync(request, ct);
        foreach (var task in request.Tasks)
            await db.ApprovalTasks.AddAsync(task, ct);
    }

    public async Task<IReadOnlyList<ApprovalRequest>> ListOverdueRequestsAsync(DateTime utcNow, CancellationToken ct = default) =>
        await db.ApprovalRequests.Include(r => r.Tasks)
            .Where(r => (r.Status == ApprovalRequestStatus.Pending || r.Status == ApprovalRequestStatus.Escalated)
                        && r.LevelDueAtUtc != null && r.LevelDueAtUtc < utcNow)
            .ToListAsync(ct);

    public Task<ApprovalHistoryEntry?> FindLastHistoryEntryAsync(long requestId, CancellationToken ct = default) =>
        db.ApprovalHistory.Where(h => h.ApprovalRequestId == requestId)
            .OrderByDescending(h => h.Sequence).FirstOrDefaultAsync(ct);

    public async Task AddHistoryEntryAsync(ApprovalHistoryEntry entry, CancellationToken ct = default) =>
        await db.ApprovalHistory.AddAsync(entry, ct);

    public async Task<IReadOnlyList<ApprovalHistoryEntry>> ListHistoryAsync(long requestId, CancellationToken ct = default) =>
        await db.ApprovalHistory.AsNoTracking().Where(h => h.ApprovalRequestId == requestId)
            .OrderBy(h => h.Sequence).ToListAsync(ct);

    public async Task<bool> IsActingDelegateAsync(string principalEmployeeId, string delegateEmployeeId, CancellationToken ct = default)
    {
        var now = DateTime.UtcNow;
        return await db.ActingDelegations.AnyAsync(d => !d.IsRevoked && d.Status == RecordStatus.Active
            && d.PrincipalEmployeeId == principalEmployeeId && d.DelegateEmployeeId == delegateEmployeeId
            && d.StartUtc <= now && d.EndUtc >= now, ct);
    }

    public async Task<string?> ResolveRoleMemberEmployeeIdAsync(string roleName, CancellationToken ct = default)
    {
        // One active member of the role, preferring users tied to an employee id.
        var now = DateTimeOffset.UtcNow;
        var query = from userRole in db.UserRoles
                    join role in db.Roles on userRole.RoleId equals role.Id
                    join user in db.Users on userRole.UserId equals user.Id
                    join employee in db.Employees on user.EmployeeId equals employee.EmployeeId
                    where role.Name == roleName
                          && (user.LockoutEnd == null || user.LockoutEnd < now)
                          && employee.LifecycleStatus == EmployeeLifecycleStatus.Active
                    select user.EmployeeId;
        var candidates = await query.Distinct().Take(5).ToListAsync(ct);
        if (candidates.Count > 0)
        {
            logger.LogDebug("Escalation role {Role} resolved to {Count} candidates", roleName, candidates.Count);
            return candidates[0];
        }
        return null;
    }
}

// ---------------------------------------------------------------------------
// Document control repository
// ---------------------------------------------------------------------------

public sealed class DocumentControlRepository(BscDbContext db) : IDocumentControlRepository
{
    public async Task<PagedResult<EvidenceDocument>> SearchDocumentsAsync(ListQueryRequest query, long? kpiRecordId,
        EvidenceDocumentStatus? status, IReadOnlySet<long>? allowedOrgUnitIds, CancellationToken ct = default)
    {
        var documents = db.EvidenceDocuments.AsNoTracking().AsQueryable();
        if (kpiRecordId.HasValue) documents = documents.Where(d => d.KpiPerformanceRecordId == kpiRecordId.Value);
        if (status.HasValue) documents = documents.Where(d => d.DocumentStatus == status.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            documents = documents.Where(d => d.FileName.ToLower().Contains(term));
        }
        if (allowedOrgUnitIds is not null)
        {
            var recordOrgUnits = db.KpiPerformanceRecords.AsNoTracking()
                .Where(r => allowedOrgUnitIds.Contains(r.OrgUnitId)).Select(r => r.Id).ToHashSet();
            documents = documents.Where(d => recordOrgUnits.Contains(d.KpiPerformanceRecordId));
        }

        var ordered = query.SortDescending ? documents.OrderByDescending(d => d.CreationDateUtc) : documents.OrderBy(d => d.FileName);
        var total = await ordered.CountAsync(ct);
        var items = await ordered.Skip((query.NormalizedPage - 1) * query.NormalizedPageSize)
            .Take(query.NormalizedPageSize).ToListAsync(ct);
        return new PagedResult<EvidenceDocument>(items, total, query.NormalizedPage, query.NormalizedPageSize);
    }

    public Task<EvidenceDocument?> FindDocumentAsync(long id, CancellationToken ct = default) =>
        db.EvidenceDocuments.FirstOrDefaultAsync(d => d.Id == id, ct);

    public async Task AddDocumentAsync(EvidenceDocument document, CancellationToken ct = default) =>
        await db.EvidenceDocuments.AddAsync(document, ct);

    public async Task AddVersionAsync(EvidenceDocumentVersion version, CancellationToken ct = default) =>
        await db.EvidenceDocumentVersions.AddAsync(version, ct);

    public async Task<IReadOnlyList<EvidenceDocumentVersion>> ListVersionsAsync(long documentId, CancellationToken ct = default) =>
        await db.EvidenceDocumentVersions.AsNoTracking().Where(v => v.EvidenceDocumentId == documentId)
            .OrderByDescending(v => v.VersionNumber).ToListAsync(ct);

    public Task<EvidenceDocumentVersion?> FindCurrentVersionAsync(long documentId, CancellationToken ct = default) =>
        db.EvidenceDocumentVersions.FirstOrDefaultAsync(v => v.EvidenceDocumentId == documentId && v.IsCurrent, ct);

    public async Task AddAccessLogAsync(EvidenceAccessLog log, CancellationToken ct = default) =>
        await db.EvidenceAccessLogs.AddAsync(log, ct);

    public async Task<IReadOnlyList<EvidenceAccessLog>> ListAccessLogsAsync(long documentId, int take = 200, CancellationToken ct = default) =>
        await db.EvidenceAccessLogs.AsNoTracking().Where(l => l.EvidenceDocumentId == documentId)
            .OrderByDescending(l => l.OccurredAtUtc).Take(take).ToListAsync(ct);

    public async Task<IReadOnlyList<DocumentRetentionPolicy>> ListRetentionPoliciesAsync(CancellationToken ct = default) =>
        await db.DocumentRetentionPolicies.AsNoTracking().Where(p => p.IsActive).ToListAsync(ct);

    public Task<DocumentRetentionPolicy?> FindRetentionPolicyAsync(long id, CancellationToken ct = default) =>
        db.DocumentRetentionPolicies.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task AddRetentionPolicyAsync(DocumentRetentionPolicy policy, CancellationToken ct = default) =>
        await db.DocumentRetentionPolicies.AddAsync(policy, ct);

    public async Task<IReadOnlyList<SegregationOfDutiesRule>> ListSoDRulesAsync(bool includeInactive = false, CancellationToken ct = default)
    {
        var query = db.SoDRules.AsNoTracking().AsQueryable();
        if (!includeInactive) query = query.Where(r => r.IsActive);
        return await query.ToListAsync(ct);
    }

    public Task<SegregationOfDutiesRule?> FindSoDRuleAsync(long id, CancellationToken ct = default) =>
        db.SoDRules.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task AddSoDRuleAsync(SegregationOfDutiesRule rule, CancellationToken ct = default) =>
        await db.SoDRules.AddAsync(rule, ct);

    public void RemoveSoDRule(SegregationOfDutiesRule rule) => db.SoDRules.Remove(rule);

    public async Task<IReadOnlyList<UserAccessReviewRecord>> ListAccessReviewsAsync(string? campaign, CancellationToken ct = default)
    {
        var query = db.AccessReviews.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(campaign)) query = query.Where(r => r.ReviewCampaign == campaign);
        return await query.OrderByDescending(r => r.CreationDateUtc).ToListAsync(ct);
    }

    public Task<UserAccessReviewRecord?> FindAccessReviewAsync(long id, CancellationToken ct = default) =>
        db.AccessReviews.FirstOrDefaultAsync(r => r.Id == id, ct);

    public async Task AddAccessReviewAsync(UserAccessReviewRecord record, CancellationToken ct = default) =>
        await db.AccessReviews.AddAsync(record, ct);

    public async Task<long?> FindDocumentOrgUnitAsync(long documentId, CancellationToken ct = default)
    {
        var document = await db.EvidenceDocuments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == documentId, ct);
        if (document is null) return null;
        return await db.KpiPerformanceRecords.AsNoTracking()
            .Where(r => r.Id == document.KpiPerformanceRecordId)
            .Select(r => (long?)r.OrgUnitId).FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<long>> ListDocumentsEligibleForDisposalAsync(DateTime utcNow, CancellationToken ct = default) =>
        await db.EvidenceDocuments.AsNoTracking()
            .Where(d => d.DisposeAfterUtc != null && d.DisposeAfterUtc < utcNow
                        && d.DocumentStatus != EvidenceDocumentStatus.Disposed && !d.LegalHold)
            .Select(d => d.Id).ToListAsync(ct);
}

// ---------------------------------------------------------------------------
// Engagement repository
// ---------------------------------------------------------------------------

public sealed class EngagementRepository(BscDbContext db) : IEngagementRepository
{
    public Task<NotificationPreference?> FindPreferenceAsync(string employeeId, string category, CancellationToken ct = default) =>
        db.NotificationPreferences.FirstOrDefaultAsync(p => p.EmployeeId == employeeId && p.Category == category, ct);

    public async Task<IReadOnlyList<NotificationPreference>> ListPreferencesAsync(string employeeId, CancellationToken ct = default) =>
        await db.NotificationPreferences.AsNoTracking().Where(p => p.EmployeeId == employeeId).ToListAsync(ct);

    public async Task AddPreferenceAsync(NotificationPreference preference, CancellationToken ct = default) =>
        await db.NotificationPreferences.AddAsync(preference, ct);

    public async Task<IReadOnlyList<NotificationTemplate>> ListTemplatesAsync(string? templateKey = null, CancellationToken ct = default)
    {
        var query = db.NotificationTemplates.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(templateKey)) query = query.Where(t => t.TemplateKey == templateKey);
        return await query.OrderBy(t => t.TemplateKey).ThenBy(t => t.Language).ToListAsync(ct);
    }

    public Task<NotificationTemplate?> FindTemplateAsync(long id, CancellationToken ct = default) =>
        db.NotificationTemplates.FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<NotificationTemplate?> FindTemplateAsync(string templateKey, string language, NotificationChannel channel, CancellationToken ct = default) =>
        db.NotificationTemplates.FirstOrDefaultAsync(t => t.TemplateKey == templateKey && t.Language == language
            && t.Channel == channel && t.IsActive, ct);

    public async Task AddTemplateAsync(NotificationTemplate template, CancellationToken ct = default) =>
        await db.NotificationTemplates.AddAsync(template, ct);

    public Task<DiscussionThread?> FindThreadAsync(long id, CancellationToken ct = default) =>
        db.DiscussionThreads.Include(t => t.Comments).FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<DiscussionThread?> FindThreadForSubjectAsync(string subjectType, long subjectEntityId, CancellationToken ct = default) =>
        db.DiscussionThreads.Include(t => t.Comments).FirstOrDefaultAsync(t => t.SubjectType == subjectType && t.SubjectEntityId == subjectEntityId, ct);

    public async Task<PagedResult<DiscussionThread>> SearchThreadsAsync(ListQueryRequest query, string? subjectType, long? subjectEntityId, CancellationToken ct = default)
    {
        var threads = db.DiscussionThreads.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(subjectType)) threads = threads.Where(t => t.SubjectType == subjectType);
        if (subjectEntityId.HasValue) threads = threads.Where(t => t.SubjectEntityId == subjectEntityId.Value);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var term = query.Search.Trim().ToLowerInvariant();
            threads = threads.Where(t => (t.Title != null && t.Title.ToLower().Contains(term)) || t.SubjectType.ToLower().Contains(term));
        }
        var ordered = query.SortDescending ? threads.OrderByDescending(t => t.CreationDateUtc) : threads.OrderBy(t => t.CreationDateUtc);
        var total = await ordered.CountAsync(ct);
        var items = await ordered.Skip((query.NormalizedPage - 1) * query.NormalizedPageSize)
            .Take(query.NormalizedPageSize).ToListAsync(ct);
        return new PagedResult<DiscussionThread>(items, total, query.NormalizedPage, query.NormalizedPageSize);
    }

    public async Task AddThreadAsync(DiscussionThread thread, CancellationToken ct = default) =>
        await db.DiscussionThreads.AddAsync(thread, ct);

    public Task<DiscussionComment?> FindCommentAsync(long commentId, CancellationToken ct = default) =>
        db.DiscussionComments.FirstOrDefaultAsync(c => c.Id == commentId, ct);

    public async Task<IReadOnlyList<string>> ResolveMentionTokensAsync(IReadOnlyList<string> tokens, CancellationToken ct = default)
    {
        if (tokens.Count == 0) return [];
        var resolved = new List<string>();
        foreach (var token in tokens)
        {
            var byId = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.EmployeeId == token, ct);
            if (byId is not null)
            {
                resolved.Add(byId.EmployeeId);
                continue;
            }
            var byEmail = await db.Employees.AsNoTracking().FirstOrDefaultAsync(e => e.Email == token.ToLowerInvariant()
                || e.Email == token + "@bsc.local", ct);
            if (byEmail is not null) resolved.Add(byEmail.EmployeeId);
        }
        return resolved.Distinct().ToList();
    }

    public Task<string?> FindEmployeeEmailAsync(string employeeId, CancellationToken ct = default) =>
        db.Employees.AsNoTracking().Where(e => e.EmployeeId == employeeId).Select(e => (string?)e.Email).FirstOrDefaultAsync(ct);
}

// ---------------------------------------------------------------------------
// Employee experience repository
// ---------------------------------------------------------------------------

public sealed class EmployeeExperienceRepository(BscDbContext db) : IEmployeeExperienceRepository
{
    public async Task<PagedResult<EmployeeCheckIn>> SearchCheckInsAsync(ListQueryRequest query, string? employeeId, long? orgUnitId, CancellationToken ct = default)
    {
        var checkIns = db.EmployeeCheckIns.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(employeeId)) checkIns = checkIns.Where(c => c.EmployeeId == employeeId);
        if (orgUnitId.HasValue) checkIns = checkIns.Where(c => c.OrgUnitId == orgUnitId.Value);
        var ordered = query.SortDescending ? checkIns.OrderByDescending(c => c.CheckInDate) : checkIns.OrderBy(c => c.CheckInDate);
        var total = await ordered.CountAsync(ct);
        var items = await ordered.Skip((query.NormalizedPage - 1) * query.NormalizedPageSize)
            .Take(query.NormalizedPageSize).ToListAsync(ct);
        return new PagedResult<EmployeeCheckIn>(items, total, query.NormalizedPage, query.NormalizedPageSize);
    }

    public Task<EmployeeCheckIn?> FindCheckInAsync(long id, CancellationToken ct = default) =>
        db.EmployeeCheckIns.Include(c => c.FollowUps).FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task AddCheckInAsync(EmployeeCheckIn checkIn, CancellationToken ct = default)
    {
        await db.EmployeeCheckIns.AddAsync(checkIn, ct);
        foreach (var followUp in checkIn.FollowUps)
            await db.CheckInFollowUps.AddAsync(followUp, ct);
    }

    public async Task<IReadOnlyList<CompetencyCatalogItem>> ListCompetenciesAsync(bool includeInactive = false, CancellationToken ct = default)
    {
        var query = db.Competencies.AsNoTracking().AsQueryable();
        if (!includeInactive) query = query.Where(c => c.IsActive);
        return await query.OrderBy(c => c.Code).ToListAsync(ct);
    }

    public Task<CompetencyCatalogItem?> FindCompetencyAsync(long id, CancellationToken ct = default) =>
        db.Competencies.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<bool> CompetencyCodeExistsAsync(string code, CancellationToken ct = default) =>
        await db.Competencies.AnyAsync(c => c.Code == code.Trim().ToUpperInvariant(), ct);

    public async Task AddCompetencyAsync(CompetencyCatalogItem item, CancellationToken ct = default) =>
        await db.Competencies.AddAsync(item, ct);

    public async Task<IReadOnlyList<CompetencyRating>> ListCompetencyRatingsAsync(string employeeId, long reportingPeriodId, CancellationToken ct = default) =>
        await db.CompetencyRatings.AsNoTracking().Where(r => r.EmployeeId == employeeId && r.ReportingPeriodId == reportingPeriodId)
            .ToListAsync(ct);

    public async Task AddCompetencyRatingAsync(CompetencyRating rating, CancellationToken ct = default) =>
        await db.CompetencyRatings.AddAsync(rating, ct);

    public async Task<PagedResult<IndividualDevelopmentPlan>> SearchIdpsAsync(ListQueryRequest query, string? employeeId, IndividualDevelopmentPlanStatus? status, CancellationToken ct = default)
    {
        var plans = db.IndividualDevelopmentPlans.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(employeeId)) plans = plans.Where(p => p.EmployeeId == employeeId);
        if (status.HasValue) plans = plans.Where(p => p.PlanStatus == status.Value);
        var ordered = query.SortDescending ? plans.OrderByDescending(p => p.CreationDateUtc) : plans.OrderBy(p => p.CreationDateUtc);
        var total = await ordered.CountAsync(ct);
        var items = await ordered.Skip((query.NormalizedPage - 1) * query.NormalizedPageSize)
            .Take(query.NormalizedPageSize).ToListAsync(ct);
        return new PagedResult<IndividualDevelopmentPlan>(items, total, query.NormalizedPage, query.NormalizedPageSize);
    }

    public Task<IndividualDevelopmentPlan?> FindIdpAsync(long id, CancellationToken ct = default) =>
        db.IndividualDevelopmentPlans.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task AddIdpAsync(IndividualDevelopmentPlan plan, CancellationToken ct = default) =>
        await db.IndividualDevelopmentPlans.AddAsync(plan, ct);

    public async Task<IReadOnlyList<RecognitionAward>> ListRecognitionAsync(string? employeeId, int take = 200, CancellationToken ct = default)
    {
        var query = db.RecognitionAwards.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(employeeId)) query = query.Where(r => r.EmployeeId == employeeId);
        return await query.OrderByDescending(r => r.AwardedAtUtc).Take(take).ToListAsync(ct);
    }

    public async Task AddRecognitionAsync(RecognitionAward award, CancellationToken ct = default) =>
        await db.RecognitionAwards.AddAsync(award, ct);

    public async Task<PagedResult<CalibrationSession>> SearchCalibrationSessionsAsync(ListQueryRequest query, CancellationToken ct = default)
    {
        var sessions = db.CalibrationSessions.AsNoTracking().AsQueryable();
        var ordered = query.SortDescending ? sessions.OrderByDescending(s => s.ScheduledAtUtc) : sessions.OrderBy(s => s.ScheduledAtUtc);
        var total = await ordered.CountAsync(ct);
        var items = await ordered.Skip((query.NormalizedPage - 1) * query.NormalizedPageSize)
            .Take(query.NormalizedPageSize).ToListAsync(ct);
        return new PagedResult<CalibrationSession>(items, total, query.NormalizedPage, query.NormalizedPageSize);
    }

    public Task<CalibrationSession?> FindCalibrationSessionAsync(long id, CancellationToken ct = default) =>
        db.CalibrationSessions.Include(s => s.Adjustments).FirstOrDefaultAsync(s => s.Id == id, ct);

    public async Task AddCalibrationSessionAsync(CalibrationSession session, CancellationToken ct = default)
    {
        await db.CalibrationSessions.AddAsync(session, ct);
        foreach (var adjustment in session.Adjustments)
            await db.CalibrationAdjustments.AddAsync(adjustment, ct);
    }

    public Task<PerformanceEvaluation?> FindEvaluationAsync(long evaluationId, CancellationToken ct = default) =>
        db.PerformanceEvaluations.FirstOrDefaultAsync(e => e.Id == evaluationId, ct);
}

// ---------------------------------------------------------------------------
// Platform repository
// ---------------------------------------------------------------------------

public sealed class PlatformRepository(BscDbContext db) : IPlatformRepository
{
    public Task<FeatureFlag?> FindFlagAsync(string featureKey, CancellationToken ct = default) =>
        db.FeatureFlags.FirstOrDefaultAsync(f => f.FeatureKey == featureKey, ct);

    public async Task<IReadOnlyList<FeatureFlag>> ListFlagsAsync(CancellationToken ct = default) =>
        await db.FeatureFlags.AsNoTracking().OrderBy(f => f.FeatureKey).ToListAsync(ct);

    public async Task AddFlagAsync(FeatureFlag flag, CancellationToken ct = default) =>
        await db.FeatureFlags.AddAsync(flag, ct);

    public async Task<IReadOnlyList<IntegrationOutboxMessage>> ListPendingOutboxAsync(int maxMessages, int maxRetries, CancellationToken ct = default) =>
        await db.IntegrationOutbox.AsNoTracking()
            .Where(m => !m.ProcessedAtUtc.HasValue && m.RetryCount < maxRetries)
            .OrderBy(m => m.OccurredAtUtc).Take(maxMessages).ToListAsync(ct);

    public async Task AddOutboxMessageAsync(IntegrationOutboxMessage message, CancellationToken ct = default) =>
        await db.IntegrationOutbox.AddAsync(message, ct);

    public Task<IntegrationOutboxMessage?> FindOutboxMessageAsync(long id, CancellationToken ct = default) =>
        db.IntegrationOutbox.FirstOrDefaultAsync(m => m.Id == id, ct);

    public async Task<IReadOnlyList<SystemApiClient>> ListApiClientsAsync(CancellationToken ct = default) =>
        await db.SystemApiClients.AsNoTracking().OrderBy(c => c.ClientName).ToListAsync(ct);

    public Task<SystemApiClient?> FindApiClientByPrefixAsync(string prefix, CancellationToken ct = default) =>
        db.SystemApiClients.FirstOrDefaultAsync(c => c.ApiKeyPrefix == prefix && c.IsActive, ct);

    public async Task AddApiClientAsync(SystemApiClient client, CancellationToken ct = default) =>
        await db.SystemApiClients.AddAsync(client, ct);

    public async Task<IReadOnlyList<HrisEmployeeSnapshot>> ListUnappliedSnapshotsAsync(int maxRows, CancellationToken ct = default) =>
        await db.HrisSnapshots.Where(s => !s.AppliedToEmployeeMaster).OrderBy(s => s.SyncedAtUtc)
            .Take(maxRows).ToListAsync(ct);

    public async Task AddHrisSnapshotAsync(HrisEmployeeSnapshot snapshot, CancellationToken ct = default) =>
        await db.HrisSnapshots.AddAsync(snapshot, ct);

    public Task<HrisEmployeeSnapshot?> FindHrisSnapshotAsync(long id, CancellationToken ct = default) =>
        db.HrisSnapshots.FirstOrDefaultAsync(s => s.Id == id, ct);

    public Task<OrgUnit?> FindOrgUnitByCodeAsync(string code, CancellationToken ct = default) =>
        db.OrgUnits.FirstOrDefaultAsync(o => o.Code == code.Trim().ToUpperInvariant(), ct);

    public async Task AddOrgUnitAsync(OrgUnit unit, CancellationToken ct = default) =>
        await db.OrgUnits.AddAsync(unit, ct);

    public Task<Employee?> FindEmployeeByEmployeeIdAsync(string employeeId, CancellationToken ct = default) =>
        db.Employees.FirstOrDefaultAsync(e => e.EmployeeId == employeeId, ct);

    public async Task AddEmployeeAsync(Employee employee, CancellationToken ct = default) =>
        await db.Employees.AddAsync(employee, ct);
}

// ---------------------------------------------------------------------------
// Tenant repository (multi-tenancy)
// ---------------------------------------------------------------------------

public sealed class TenantRepository(BscDbContext db) : ITenantRepository
{
    public Task<Tenant?> FindTenantAsync(long id, CancellationToken ct = default) =>
        db.Tenants.FirstOrDefaultAsync(t => t.Id == id, ct);

    public Task<Tenant?> FindTenantByCodeAsync(string tenantCode, CancellationToken ct = default) =>
        db.Tenants.FirstOrDefaultAsync(t => t.TenantCode == tenantCode.Trim().ToUpperInvariant(), ct);

    public Task<Tenant?> FindDefaultTenantAsync(CancellationToken ct = default) =>
        db.Tenants.FirstOrDefaultAsync(t => t.IsDefault && t.Status == RecordStatus.Active, ct)
        ?? db.Tenants.FirstOrDefaultAsync(t => t.Status == RecordStatus.Active, ct);

    public async Task<IReadOnlyList<Tenant>> ListTenantsAsync(bool includeInactive = false, CancellationToken ct = default)
    {
        var query = db.Tenants.AsNoTracking().AsQueryable();
        if (!includeInactive) query = query.Where(t => t.Status == RecordStatus.Active);
        return await query.OrderBy(t => t.Name).ToListAsync(ct);
    }

    public async Task AddTenantAsync(Tenant tenant, CancellationToken ct = default) =>
        await db.Tenants.AddAsync(tenant, ct);

    public async Task<bool> TenantCodeExistsAsync(string tenantCode, CancellationToken ct = default) =>
        await db.Tenants.AnyAsync(t => t.TenantCode == tenantCode.Trim().ToUpperInvariant(), ct);

    public async Task<bool> HostDomainExistsAsync(string hostDomain, CancellationToken ct = default) =>
        await db.Tenants.AnyAsync(t => t.HostDomain == hostDomain.Trim().ToLowerInvariant(), ct);
}

// ---------------------------------------------------------------------------
// Competency framework repository
// ---------------------------------------------------------------------------

public sealed class CompetencyFrameworkRepository(BscDbContext db) : ICompetencyFrameworkRepository
{
    public Task<CompetencyCatalogItem?> FindCompetencyAsync(long id, CancellationToken ct = default) =>
        db.Competencies.FirstOrDefaultAsync(c => c.Id == id, ct);

    public async Task<IReadOnlyList<CompetencyLevelDefinition>> ListLevelsAsync(long competencyId, CancellationToken ct = default) =>
        await db.CompetencyLevels.AsNoTracking().Where(l => l.CompetencyCatalogItemId == competencyId)
            .OrderBy(l => l.LevelNumber).ToListAsync(ct);

    public Task<CompetencyLevelDefinition?> FindLevelAsync(long id, CancellationToken ct = default) =>
        db.CompetencyLevels.FirstOrDefaultAsync(l => l.Id == id, ct);

    public async Task AddLevelAsync(CompetencyLevelDefinition level, CancellationToken ct = default) =>
        await db.CompetencyLevels.AddAsync(level, ct);

    public void RemoveLevel(CompetencyLevelDefinition level) => db.CompetencyLevels.Remove(level);

    public async Task<IReadOnlyList<RoleCompetencyProfile>> ListRoleProfileAsync(string roleName, CancellationToken ct = default) =>
        await db.RoleCompetencyProfiles.AsNoTracking().Where(p => p.RoleName == roleName.Trim()).ToListAsync(ct);

    public async Task<IReadOnlyList<RoleCompetencyProfile>> ListAllRoleProfilesAsync(CancellationToken ct = default) =>
        await db.RoleCompetencyProfiles.AsNoTracking().OrderBy(p => p.RoleName).ToListAsync(ct);

    public Task<RoleCompetencyProfile?> FindRoleProfileAsync(long id, CancellationToken ct = default) =>
        db.RoleCompetencyProfiles.FirstOrDefaultAsync(p => p.Id == id, ct);

    public async Task AddRoleProfileAsync(RoleCompetencyProfile profile, CancellationToken ct = default) =>
        await db.RoleCompetencyProfiles.AddAsync(profile, ct);

    public void RemoveRoleProfile(RoleCompetencyProfile profile) => db.RoleCompetencyProfiles.Remove(profile);

    public async Task<IReadOnlyList<CompetencyRating>> ListRatingsAsync(IReadOnlyCollection<string> employeeIds, long reportingPeriodId, CancellationToken ct = default) =>
        employeeIds.Count == 0
            ? []
            : await db.CompetencyRatings.AsNoTracking()
                .Where(r => employeeIds.Contains(r.EmployeeId) && r.ReportingPeriodId == reportingPeriodId)
                .ToListAsync(ct);

    public async Task<IReadOnlyList<Employee>> ListEmployeesInOrgUnitAsync(long orgUnitId, CancellationToken ct = default) =>
        await db.Employees.AsNoTracking().Where(e => e.OrgUnitId == orgUnitId && e.LifecycleStatus == EmployeeLifecycleStatus.Active)
            .ToListAsync(ct);

    public Task<string?> FindEmployeeJobTitleAsync(string employeeId, CancellationToken ct = default) =>
        db.Employees.AsNoTracking().Where(e => e.EmployeeId == employeeId).Select(e => (string?)e.JobTitle).FirstOrDefaultAsync(ct);
}

// ---------------------------------------------------------------------------
// Analytics repository
// ---------------------------------------------------------------------------

public sealed class AnalyticsRepository(BscDbContext db) : IAnalyticsRepository
{
    public async Task<IReadOnlyList<KpiPerformanceRecord>> ListRecordsForPeriodsAsync(IReadOnlyCollection<long> reportingPeriodIds, CancellationToken ct = default) =>
        reportingPeriodIds.Count == 0
            ? []
            : await db.KpiPerformanceRecords.AsNoTracking().Where(r => reportingPeriodIds.Contains(r.ReportingPeriodId)).ToListAsync(ct);

    public async Task<IReadOnlyList<KpiPerformanceRecord>> ListRecordsForKpiAsync(long kpiDefinitionId, CancellationToken ct = default) =>
        await db.KpiPerformanceRecords.AsNoTracking().Where(r => r.KpiDefinitionId == kpiDefinitionId)
            .OrderBy(r => r.ReportingPeriodId).ToListAsync(ct);

    public async Task<IReadOnlyList<KpiDefinition>> ListKpiDefinitionsAsync(IReadOnlyCollection<long>? orgUnitIds = null, CancellationToken ct = default)
    {
        var query = db.KpiDefinitions.AsNoTracking().Where(k => k.Status == RecordStatus.Active).AsQueryable();
        if (orgUnitIds is { Count: > 0 }) query = query.Where(k => orgUnitIds.Contains(k.OrgUnitId));
        return await query.OrderBy(k => k.Code).ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ReportingPeriod>> ListRecentReportingPeriodsAsync(int take, CancellationToken ct = default) =>
        await db.ReportingPeriods.AsNoTracking().OrderByDescending(p => p.EndDate).Take(take).ToListAsync(ct);

    public async Task<IReadOnlyList<EpdmsRecord>> ListRecentEpdmsRecordsAsync(int take, CancellationToken ct = default) =>
        await db.EpdmsRecords.AsNoTracking().OrderByDescending(e => e.CreationDateUtc).Take(take).ToListAsync(ct);
}
