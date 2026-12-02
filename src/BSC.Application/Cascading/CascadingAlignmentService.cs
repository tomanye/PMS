using BSC.Application.Abstractions;
using BSC.Domain.Scorecard;
using BSC.Shared;
using MediatR;

namespace BSC.Application.Cascading;

public sealed record CascadingTreeNodeDto(
    long ObjectiveId,
    string Code,
    string Title,
    PerspectiveKind Perspective,
    OrgHierarchyLevel HierarchyLevel,
    long OrgUnitId,
    string OrgUnitName,
    string? OwnerEmployeeId,
    decimal WeightPercent,
    int KpiCount,
    decimal AchievementPercent,
    string Status,
    bool HasMissingTargets,
    bool IsOrphaned,
    CascadeApprovalStatus LinkApprovalStatus,
    IReadOnlyList<CascadingTreeNodeDto> Children);

public sealed record PerspectiveAlignmentSummaryDto(
    PerspectiveKind Perspective,
    int TotalObjectives,
    int AlignedObjectives,
    int UnalignedObjectives,
    decimal CoveragePercent,
    decimal AverageAchievementPercent);

public sealed record CascadeLinkDto(
    long Id,
    long ParentObjectiveId,
    string ParentCode,
    string ParentTitle,
    long ChildObjectiveId,
    string ChildCode,
    string ChildTitle,
    PerspectiveKind Perspective,
    decimal ContributionWeightPercent,
    CascadeApprovalStatus ApprovalStatus,
    string? AlignmentNotes);

public sealed record CascadingTreeOverviewDto(
    decimal AlignmentCoveragePercent,
    int TotalObjectives,
    int OrphanedObjectivesCount,
    int MissingTargetKpisCount,
    IReadOnlyList<PerspectiveAlignmentSummaryDto> ByPerspective,
    IReadOnlyList<CascadeLinkDto> PendingApprovals,
    IReadOnlyList<CascadingTreeNodeDto> Roots);

public sealed record CascadeObjectiveCommand(
    long ParentObjectiveId,
    long ChildObjectiveId,
    decimal ContributionWeightPercent,
    string? AlignmentNotes) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.CascadingCreate;
}

public sealed record ReviewCascadeLinkCommand(long LinkId, bool Approve, string? Comments) : ICommand, IRequirePermission
{
    public string RequiredPermission => Approve ? BscPermissions.CascadingApprove : BscPermissions.CascadingReject;
}

public sealed record CascadeKpiCommand(
    long ParentKpiId,
    string ChildCode,
    long ChildObjectiveId,
    long ChildOrgUnitId,
    OrgHierarchyLevel ChildLevel,
    decimal CustomizedTarget,
    decimal WeightPercent,
    string? OwnerEmployeeId) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.CascadingCreate;
}

public interface ICascadeLinkWriteRepository
{
    Task<ObjectiveCascadeLink?> FindCascadeLinkAsync(long linkId, CancellationToken ct = default);
    Task AddKpiAsync(KpiDefinition kpi, CancellationToken ct = default);
}

public sealed class CascadeObjectiveHandler(
    IBscWriteRepository writeRepo,
    IBscReadRepository readRepo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<CascadeObjectiveCommand, Result<long>>
{
    public async Task<Result<long>> Handle(CascadeObjectiveCommand request, CancellationToken ct)
    {
        var parent = await writeRepo.FindObjectiveAsync(request.ParentObjectiveId, ct);
        var child = await writeRepo.FindObjectiveAsync(request.ChildObjectiveId, ct);
        if (parent is null || child is null)
            return Result<long>.Failure("Both parent and child strategic objectives must exist.");

        // Cycle prevention across existing links (BFS from ChildObjectiveId)
        var existingLinks = await readRepo.GetCascadeLinksAsync(ct);
        var adjacency = existingLinks.GroupBy(l => l.ParentObjectiveId).ToDictionary(g => g.Key, g => g.Select(x => x.ChildObjectiveId).ToList());
        var queue = new Queue<long>();
        var visited = new HashSet<long>();
        queue.Enqueue(child.Id);
        while (queue.Count > 0)
        {
            var curr = queue.Dequeue();
            if (curr == parent.Id)
                return Result<long>.Failure("Circular cascading relationship detected.");
            if (visited.Add(curr) && adjacency.TryGetValue(curr, out var nexts))
                foreach (var n in nexts) queue.Enqueue(n);
        }

        var link = ObjectiveCascadeLink.Create(
            parent,
            child,
            request.ContributionWeightPercent,
            request.AlignmentNotes,
            currentUser.EmployeeId.Value,
            enforceSamePerspective: true);

        if (link.IsFailure) return Result<long>.Failure(link.Error!);

        await writeRepo.AddCascadeLinkAsync(link.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(link.Value!.Id);
    }
}

public sealed class ReviewCascadeLinkHandler(
    ICascadeLinkWriteRepository linkRepo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<ReviewCascadeLinkCommand, Result>
{
    public async Task<Result> Handle(ReviewCascadeLinkCommand request, CancellationToken ct)
    {
        var link = await linkRepo.FindCascadeLinkAsync(request.LinkId, ct);
        if (link is null) return Result.Failure("Cascade link not found.");
        link.Review(request.Approve, currentUser.EmployeeId.Value, request.Comments);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class CascadeKpiHandler(
    IBscWriteRepository writeRepo,
    ICascadeLinkWriteRepository kpiWriteRepo,
    IUnitOfWork uow) : IRequestHandler<CascadeKpiCommand, Result<long>>
{
    public async Task<Result<long>> Handle(CascadeKpiCommand request, CancellationToken ct)
    {
        var parentKpi = await writeRepo.FindKpiAsync(request.ParentKpiId, ct);
        if (parentKpi is null) return Result<long>.Failure("Parent KPI not found.");

        var childRes = parentKpi.CascadeToChild(
            request.ChildCode, request.ChildObjectiveId, request.ChildOrgUnitId,
            request.ChildLevel, request.CustomizedTarget, request.WeightPercent, request.OwnerEmployeeId);

        if (childRes.IsFailure) return Result<long>.Failure(childRes.Error!);
        await kpiWriteRepo.AddKpiAsync(childRes.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(childRes.Value!.Id);
    }
}

public sealed record GetHierarchicalTreeQuery(
    long? OrgUnitId,
    PerspectiveKind? Perspective,
    long? ReportingPeriodId,
    bool BranchesOnly = false) : IQuery<CascadingTreeOverviewDto>;

public sealed class GetHierarchicalTreeHandler(IBscReadRepository readRepo)
    : IRequestHandler<GetHierarchicalTreeQuery, CascadingTreeOverviewDto>
{
    public async Task<CascadingTreeOverviewDto> Handle(GetHierarchicalTreeQuery request, CancellationToken ct)
    {
        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);
        var allObjectives = await readRepo.GetObjectivesAsync(null, request.Perspective, ct);
        var links = await readRepo.GetCascadeLinksAsync(ct);
        var kpis = await readRepo.GetKpisAsync(null, null, ct);
        var records = await readRepo.GetKpiRecordsAsync(null, request.ReportingPeriodId, null, ct);

        var objMap = allObjectives.ToDictionary(o => o.Id);
        var childrenByParent = links
            .GroupBy(l => l.ParentObjectiveId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var linkedChildren = links.Where(l => l.ApprovalStatus != CascadeApprovalStatus.Rejected).Select(l => l.ChildObjectiveId).ToHashSet();

        var filteredObjIds = allObjectives
            .Where(o => (!request.OrgUnitId.HasValue || o.OrgUnitId == request.OrgUnitId.Value) &&
                        (!request.BranchesOnly || (units.TryGetValue(o.OrgUnitId, out var u) && u.IsBranch)))
            .Select(o => o.Id)
            .ToHashSet();

        CascadingTreeNodeDto BuildNode(StrategicObjective obj, CascadeApprovalStatus linkStatus, HashSet<long> visited)
        {
            visited.Add(obj.Id);
            var unitName = units.TryGetValue(obj.OrgUnitId, out var u) ? u.Name : "Enterprise";
            var objKpis = kpis.Where(k => k.ObjectiveId == obj.Id).ToList();

            var validScores = objKpis.Select(k =>
                records.Where(r => r.KpiDefinitionId == k.Id)
                       .OrderByDescending(r => r.SubmittedAtUtc)
                       .Select(r => (decimal?)r.AchievementPercent)
                       .FirstOrDefault()).Where(s => s.HasValue).Select(s => s!.Value).ToList();

            var missingTargets = objKpis.Any(k => k.AnnualTargetValue == 0m) || validScores.Count < objKpis.Count;

            var childNodes = new List<CascadingTreeNodeDto>();
            decimal weightedChildScoreSum = 0m;
            decimal childWeightTotal = 0m;

            if (childrenByParent.TryGetValue(obj.Id, out var childLinks))
            {
                foreach (var cl in childLinks)
                {
                    if (visited.Contains(cl.ChildObjectiveId)) continue;
                    if (objMap.TryGetValue(cl.ChildObjectiveId, out var childObj))
                    {
                        var node = BuildNode(childObj, cl.ApprovalStatus, [.. visited]);
                        childNodes.Add(node);
                        if (cl.ApprovalStatus == CascadeApprovalStatus.Approved)
                        {
                            weightedChildScoreSum += node.AchievementPercent * cl.ContributionWeightPercent;
                            childWeightTotal += cl.ContributionWeightPercent;
                        }
                    }
                }
            }

            decimal ach = validScores.Count > 0
                ? Math.Round(validScores.Average(), 2)
                : childWeightTotal > 0
                    ? Math.Round(weightedChildScoreSum / childWeightTotal, 2)
                    : childNodes.Count > 0
                        ? Math.Round(childNodes.Average(c => c.AchievementPercent), 2)
                        : 0m;

            var status = ach >= 105m ? "Exceeded" : ach >= 80m ? "OnTrack" : ach >= 60m ? "AtRisk" : "OffTrack";
            var isOrphan = obj.HierarchyLevel > OrgHierarchyLevel.CEO && !linkedChildren.Contains(obj.Id);

            return new CascadingTreeNodeDto(
                obj.Id, obj.Code, obj.Title, obj.Perspective, obj.HierarchyLevel,
                obj.OrgUnitId, unitName, obj.OwnerEmployeeId, obj.WeightPercent,
                objKpis.Count, ach, status, missingTargets, isOrphan, linkStatus, childNodes);
        }

        var rootObjectives = allObjectives
            .Where(o => (!linkedChildren.Contains(o.Id) || o.HierarchyLevel == OrgHierarchyLevel.CEO) &&
                        (filteredObjIds.Count == 0 || filteredObjIds.Contains(o.Id)))
            .OrderBy(o => o.Perspective)
            .ThenBy(o => o.HierarchyLevel)
            .ToList();

        var roots = rootObjectives.Select(r => BuildNode(r, CascadeApprovalStatus.Approved, [])).ToList();

        var byPerspective = Enum.GetValues<PerspectiveKind>().Select(p =>
        {
            var pObjs = allObjectives.Where(o => o.Perspective == p).ToList();
            var nonTop = pObjs.Where(o => o.HierarchyLevel > OrgHierarchyLevel.CEO).ToList();
            var aligned = nonTop.Count(o => linkedChildren.Contains(o.Id));
            var unaligned = nonTop.Count - aligned;
            var cov = nonTop.Count == 0 ? 100m : Math.Round((decimal)aligned / nonTop.Count * 100m, 1);
            var pRootScores = roots.Where(r => r.Perspective == p).Select(r => r.AchievementPercent).ToList();
            var avg = pRootScores.Count == 0 ? 0m : Math.Round(pRootScores.Average(), 1);
            return new PerspectiveAlignmentSummaryDto(p, pObjs.Count, aligned, unaligned, cov, avg);
        }).ToList();

        var pending = links.Where(l => l.ApprovalStatus == CascadeApprovalStatus.PendingApproval).Select(l =>
        {
            objMap.TryGetValue(l.ParentObjectiveId, out var p);
            objMap.TryGetValue(l.ChildObjectiveId, out var c);
            return new CascadeLinkDto(l.Id, l.ParentObjectiveId, p?.Code ?? "?", p?.Title ?? "?",
                l.ChildObjectiveId, c?.Code ?? "?", c?.Title ?? "?", l.Perspective,
                l.ContributionWeightPercent, l.ApprovalStatus, l.AlignmentNotes);
        }).ToList();

        var nonCeoCount = allObjectives.Count(o => o.HierarchyLevel > OrgHierarchyLevel.CEO);
        var orphanCount = allObjectives.Count(o => o.HierarchyLevel > OrgHierarchyLevel.CEO && !linkedChildren.Contains(o.Id));
        var coverage = nonCeoCount == 0 ? 100m : Math.Round((decimal)(nonCeoCount - orphanCount) / nonCeoCount * 100m, 1);
        var missingKpis = kpis.Count(k => k.AnnualTargetValue == 0m);

        return new CascadingTreeOverviewDto(coverage, allObjectives.Count, orphanCount, missingKpis, byPerspective, pending, roots);
    }
}
