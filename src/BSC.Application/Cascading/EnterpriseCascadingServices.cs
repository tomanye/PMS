using BSC.Application.Abstractions;
using BSC.Domain.Scorecard;
using BSC.Shared;
using MediatR;

namespace BSC.Application.Cascading;

public sealed record TraceabilityHopDto(
    long ObjectiveId,
    string Code,
    string Title,
    string? TitleAm,
    PerspectiveKind Perspective,
    OrgHierarchyLevel HierarchyLevel,
    string OrgUnitName,
    decimal WeightPercent,
    decimal ContributionWeightPercent);

public sealed record ReverseTraceabilityDto(
    long? KpiId,
    string? KpiCode,
    string? KpiName,
    IReadOnlyList<TraceabilityHopDto> ChainFromLeafToCorporate,
    bool ReachesCorporateObjective);

public sealed record StrategicGapReportDto(
    int TotalObjectives,
    int UnalignedObjectivesCount,
    int OrphanKpisCount,
    int MissingQuarterlyTargetsCount,
    bool PerspectiveWeightsBalanced,
    decimal PerspectiveWeightSum,
    IReadOnlyList<string> UnalignedObjectives,
    IReadOnlyList<string> OrphanKpis,
    IReadOnlyList<string> MissingTargetAlerts,
    IReadOnlyList<PerspectiveAlignmentSummaryDto> PerspectiveHeatmap);

public sealed record DesignerTreeRowDto(
    long Id,
    long? ParentId,
    string NodeType, // "Objective", "KPI", "Initiative"
    string Code,
    string Title,
    string? TitleAm,
    PerspectiveKind Perspective,
    OrgHierarchyLevel HierarchyLevel,
    long OrgUnitId,
    string OrgUnitName,
    decimal WeightPercent,
    decimal AchievementPercent,
    PerformanceTier Tier,
    bool IsOrphaned,
    bool IsSupportingObjective,
    string? ResponsibleOwner);

public sealed record DesignerWorkspaceDto(
    long StrategyMapId,
    string MapTitle,
    string? MapTitleAm,
    IReadOnlyList<DesignerTreeRowDto> TreeNodes,
    IReadOnlyList<CascadeLinkDto> CascadeLinks,
    IReadOnlyList<KpiDefinition> UnassignedOrAllKpis,
    IReadOnlyList<KpiInitiative> AllInitiatives);

// --- Commands for Drag-and-Drop Designer ---
public sealed record MoveObjectiveTierCommand(
    long ObjectiveId,
    long TargetOrgUnitId,
    OrgHierarchyLevel TargetLevel,
    long? NewParentObjectiveId) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.CascadingCreate;
}

public sealed record AssignKpiToObjectiveCommand(long KpiId, long TargetObjectiveId) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.KpisUpdate;
}
public sealed record AssignInitiativeToObjectiveCommand(long InitiativeId, long TargetObjectiveId) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.InitiativesUpdate;
}
public sealed record DeleteOrArchiveCascadeLinkCommand(long LinkId) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.CascadingReject;
}

public interface IDesignerWriteRepository
{
    Task<KpiInitiative?> FindInitiativeAsync(long id, CancellationToken ct = default);
    Task RemoveCascadeLinksForChildAsync(long childObjectiveId, CancellationToken ct = default);
    Task RemoveCascadeLinkAsync(long linkId, CancellationToken ct = default);
}

public sealed class MoveObjectiveTierHandler(
    IBscWriteRepository writeRepo,
    IBscReadRepository readRepo,
    IDesignerWriteRepository designerRepo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<MoveObjectiveTierCommand, Result>
{
    public async Task<Result> Handle(MoveObjectiveTierCommand request, CancellationToken ct)
    {
        var obj = await writeRepo.FindObjectiveAsync(request.ObjectiveId, ct);
        if (obj is null) return Result.Failure("Objective not found.");

        if (request.NewParentObjectiveId.HasValue)
        {
            if (request.NewParentObjectiveId.Value == obj.Id)
                return Result.Failure("An objective cannot be dragged onto itself.");

            var parent = await writeRepo.FindObjectiveAsync(request.NewParentObjectiveId.Value, ct);
            if (parent is null) return Result.Failure("Target parent objective not found.");

            if (parent.Perspective != obj.Perspective)
                return Result.Failure($"Invalid drag move: cannot link {obj.Perspective} objective under {parent.Perspective} parent.");

            if (request.TargetLevel <= parent.HierarchyLevel)
                return Result.Failure($"Invalid drag move: child tier ({request.TargetLevel}) must be lower than parent tier ({parent.HierarchyLevel}).");

            // Cycle check
            var allLinks = await readRepo.GetCascadeLinksAsync(ct);
            var adj = allLinks.GroupBy(l => l.ParentObjectiveId).ToDictionary(g => g.Key, g => g.Select(x => x.ChildObjectiveId).ToList());
            var q = new Queue<long>();
            var visited = new HashSet<long>();
            q.Enqueue(obj.Id);
            while (q.Count > 0)
            {
                var curr = q.Dequeue();
                if (curr == parent.Id)
                    return Result.Failure("Invalid drag move: circular cascading hierarchy detected.");
                if (visited.Add(curr) && adj.TryGetValue(curr, out var nexts))
                    foreach (var n in nexts) q.Enqueue(n);
            }

            var tierRes = obj.ReassignTier(request.TargetOrgUnitId, request.TargetLevel, currentUser.EmployeeId.Value);
            if (tierRes.IsFailure) return tierRes;

            await designerRepo.RemoveCascadeLinksForChildAsync(obj.Id, ct);
            var newLink = ObjectiveCascadeLink.Create(parent, obj, 100m, "Reparented via Drag-and-Drop Designer", currentUser.EmployeeId.Value);
            if (newLink.IsFailure) return Result.Failure(newLink.Error!);
            newLink.Value!.Review(true, currentUser.EmployeeId.Value, "Auto-approved drag alignment");
            await writeRepo.AddCascadeLinkAsync(newLink.Value, ct);
        }
        else
        {
            var tierRes = obj.ReassignTier(request.TargetOrgUnitId, request.TargetLevel, currentUser.EmployeeId.Value);
            if (tierRes.IsFailure) return tierRes;
        }

        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class AssignKpiToObjectiveHandler(
    IBscWriteRepository writeRepo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<AssignKpiToObjectiveCommand, Result>
{
    public async Task<Result> Handle(AssignKpiToObjectiveCommand request, CancellationToken ct)
    {
        var kpi = await writeRepo.FindKpiAsync(request.KpiId, ct);
        var obj = await writeRepo.FindObjectiveAsync(request.TargetObjectiveId, ct);
        if (kpi is null || obj is null) return Result.Failure("KPI or Target Objective not found.");

        var res = kpi.ReassignObjective(obj.Id, currentUser.EmployeeId.Value);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class AssignInitiativeToObjectiveHandler(
    IDesignerWriteRepository designerRepo,
    IBscWriteRepository writeRepo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<AssignInitiativeToObjectiveCommand, Result>
{
    public async Task<Result> Handle(AssignInitiativeToObjectiveCommand request, CancellationToken ct)
    {
        var init = await designerRepo.FindInitiativeAsync(request.InitiativeId, ct);
        var obj = await writeRepo.FindObjectiveAsync(request.TargetObjectiveId, ct);
        if (init is null || obj is null) return Result.Failure("Initiative or Target Objective not found.");

        var res = init.ReassignObjective(obj.Id, currentUser.EmployeeId.Value);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class DeleteOrArchiveCascadeLinkHandler(
    IDesignerWriteRepository designerRepo,
    IUnitOfWork uow) : IRequestHandler<DeleteOrArchiveCascadeLinkCommand, Result>
{
    public async Task<Result> Handle(DeleteOrArchiveCascadeLinkCommand request, CancellationToken ct)
    {
        await designerRepo.RemoveCascadeLinkAsync(request.LinkId, ct);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

// --- Queries ---
public sealed record TraceUpwardKpiQuery(long KpiId) : IQuery<ReverseTraceabilityDto?>;
public sealed record GetStrategicGapAnalysisQuery(long? StrategyMapId = null) : IQuery<StrategicGapReportDto>;
public sealed record GetDesignerWorkspaceQuery(long StrategyMapId) : IQuery<DesignerWorkspaceDto?>;

public sealed class EnterpriseCascadingQueryHandlers(
    IBscReadRepository readRepo,
    Scorecard.IStrategyMapAndObjectiveRepository mapRepo,
    Scorecard.IEnterprisePlanRepository planRepo) :
    IRequestHandler<TraceUpwardKpiQuery, ReverseTraceabilityDto?>,
    IRequestHandler<GetStrategicGapAnalysisQuery, StrategicGapReportDto>,
    IRequestHandler<GetDesignerWorkspaceQuery, DesignerWorkspaceDto?>
{
    public async Task<ReverseTraceabilityDto?> Handle(TraceUpwardKpiQuery request, CancellationToken ct)
    {
        var kpis = await readRepo.GetKpisAsync(null, null, ct);
        var kpi = kpis.FirstOrDefault(k => k.Id == request.KpiId);
        if (kpi is null) return null;

        var objs = (await readRepo.GetObjectivesAsync(null, null, ct)).ToDictionary(o => o.Id);
        var links = await readRepo.GetCascadeLinksAsync(ct);
        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);

        var parentByChild = links
            .Where(l => l.ApprovalStatus != CascadeApprovalStatus.Rejected)
            .GroupBy(l => l.ChildObjectiveId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.ContributionWeightPercent).First());

        var chain = new List<TraceabilityHopDto>();
        var visited = new HashSet<long>();
        long? cursor = kpi.ObjectiveId;
        bool reachesCorporate = false;

        while (cursor.HasValue && visited.Add(cursor.Value) && objs.TryGetValue(cursor.Value, out var obj))
        {
            parentByChild.TryGetValue(obj.Id, out var parentLink);
            var unitName = units.TryGetValue(obj.OrgUnitId, out var u) ? u.Name : "Enterprise";
            chain.Add(new TraceabilityHopDto(
                obj.Id, obj.Code, obj.Title, obj.TitleAm, obj.Perspective, obj.HierarchyLevel,
                unitName, obj.WeightPercent, parentLink?.ContributionWeightPercent ?? 100m));

            if (obj.HierarchyLevel == OrgHierarchyLevel.CEO)
            {
                reachesCorporate = true;
                break;
            }
            cursor = parentLink?.ParentObjectiveId;
        }

        return new ReverseTraceabilityDto(kpi.Id, kpi.Code, kpi.Name, chain, reachesCorporate);
    }

    public async Task<StrategicGapReportDto> Handle(GetStrategicGapAnalysisQuery request, CancellationToken ct)
    {
        var objs = await readRepo.GetObjectivesAsync(null, null, ct);
        var links = await readRepo.GetCascadeLinksAsync(ct);
        var kpis = await readRepo.GetKpisAsync(null, null, ct);
        var qTargets = await planRepo.ListQuarterlyTargetsAsync(null, null, ct);
        var weights = request.StrategyMapId.HasValue
            ? await planRepo.GetPerspectiveWeightsAsync(request.StrategyMapId.Value, null, ct)
            : [];

        var linkedChildren = links.Where(l => l.ApprovalStatus != CascadeApprovalStatus.Rejected).Select(l => l.ChildObjectiveId).ToHashSet();
        var activeObjIds = objs.Select(o => o.Id).ToHashSet();
        var qTargetKpiIds = qTargets.Select(q => q.KpiDefinitionId).ToHashSet();

        var unaligned = objs
            .Where(o => o.HierarchyLevel > OrgHierarchyLevel.CEO && !linkedChildren.Contains(o.Id))
            .Select(o => $"[{o.Perspective}] {o.Code} — {o.TitleAm ?? o.Title} ({o.HierarchyLevel})")
            .ToList();

        var orphanKpis = kpis
            .Where(k => !activeObjIds.Contains(k.ObjectiveId))
            .Select(k => $"{k.Code} — {k.NameAm ?? k.Name}")
            .ToList();

        var missingTargets = kpis
            .Where(k => k.AnnualTargetValue == 0m && !qTargetKpiIds.Contains(k.Id))
            .Select(k => $"{k.Code} — {k.NameAm ?? k.Name} (Missing annual/quarterly targets)")
            .ToList();

        var weightSum = weights.Count == 4 ? Math.Round(weights.Sum(w => w.WeightPercent), 2) : 100m;
        var balanced = weightSum == 100m;

        var heatmap = Enum.GetValues<PerspectiveKind>().Select(p =>
        {
            var pObjs = objs.Where(o => o.Perspective == p).ToList();
            var nonCeo = pObjs.Where(o => o.HierarchyLevel > OrgHierarchyLevel.CEO).ToList();
            var alignedCount = nonCeo.Count(o => linkedChildren.Contains(o.Id));
            var cov = nonCeo.Count == 0 ? 100m : Math.Round((decimal)alignedCount / nonCeo.Count * 100m, 1);
            return new PerspectiveAlignmentSummaryDto(p, pObjs.Count, alignedCount, nonCeo.Count - alignedCount, cov, 0m);
        }).ToList();

        return new StrategicGapReportDto(
            objs.Count, unaligned.Count, orphanKpis.Count, missingTargets.Count,
            balanced, weightSum, unaligned, orphanKpis, missingTargets, heatmap);
    }

    public async Task<DesignerWorkspaceDto?> Handle(GetDesignerWorkspaceQuery request, CancellationToken ct)
    {
        var map = await mapRepo.FindStrategyMapWithDetailsAsync(request.StrategyMapId, ct);
        if (map is null) return null;

        var units = (await readRepo.GetOrgUnitsAsync(ct)).ToDictionary(u => u.Id);
        var links = await readRepo.GetCascadeLinksAsync(ct);
        var kpis = await readRepo.GetKpisAsync(null, null, ct);
        var inits = await readRepo.GetInitiativesAsync(null, ct);
        var records = await readRepo.GetKpiRecordsAsync(null, null, null, ct);

        var parentByChild = links
            .Where(l => l.ApprovalStatus != CascadeApprovalStatus.Rejected)
            .GroupBy(l => l.ChildObjectiveId)
            .ToDictionary(g => g.Key, g => g.First().ParentObjectiveId);

        var activeObjs = map.Objectives.Where(o => o.Status == RecordStatus.Active).ToList();
        var objMap = activeObjs.ToDictionary(o => o.Id);

        var rows = new List<DesignerTreeRowDto>();
        foreach (var o in activeObjs.OrderBy(x => x.Perspective).ThenBy(x => x.HierarchyLevel))
        {
            parentByChild.TryGetValue(o.Id, out var pId);
            var oKpis = kpis.Where(k => k.ObjectiveId == o.Id).ToList();
            var scores = oKpis.Select(k => records.Where(r => r.KpiDefinitionId == k.Id).OrderByDescending(r => r.SubmittedAtUtc).Select(r => (decimal?)r.AchievementPercent).FirstOrDefault()).Where(x => x.HasValue).Select(x => x!.Value).ToList();
            var ach = scores.Count == 0 ? 0m : Math.Round(scores.Average(), 1);
            var tier = EnterpriseKpiScoringEngine.ClassifyTier(ach);
            var isOrphan = o.HierarchyLevel > OrgHierarchyLevel.CEO && !parentByChild.ContainsKey(o.Id);
            var uName = units.TryGetValue(o.OrgUnitId, out var u) ? u.Name : "Enterprise";

            rows.Add(new DesignerTreeRowDto(
                o.Id, pId > 0 ? pId : null, "Objective", o.Code, o.Title, o.TitleAm,
                o.Perspective, o.HierarchyLevel, o.OrgUnitId, uName, o.WeightPercent,
                ach, tier, isOrphan, o.IsSupportingObjective, o.ResponsibleOwnerName ?? o.OwnerEmployeeId));
        }

        var linkDtos = links.Where(l => objMap.ContainsKey(l.ParentObjectiveId) && objMap.ContainsKey(l.ChildObjectiveId))
            .Select(l =>
            {
                var p = objMap[l.ParentObjectiveId];
                var c = objMap[l.ChildObjectiveId];
                return new CascadeLinkDto(l.Id, p.Id, p.Code, p.Title, c.Id, c.Code, c.Title, l.Perspective, l.ContributionWeightPercent, l.ApprovalStatus, l.AlignmentNotes);
            }).ToList();

        return new DesignerWorkspaceDto(map.Id, map.Title, map.TitleAm, rows, linkDtos, kpis, inits);
    }
}
