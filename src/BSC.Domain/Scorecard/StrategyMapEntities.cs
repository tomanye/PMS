using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.Scorecard;

public sealed record ObjectiveCascadedDomainEvent(long ParentObjectiveId, long ChildObjectiveId, decimal ContributionWeight) : DomainEventBase;
public sealed record CascadeLinkReviewedDomainEvent(long LinkId, CascadeApprovalStatus Status, string ReviewerId) : DomainEventBase;

public sealed class StrategyMap : AggregateRoot<long>
{
    private readonly List<StrategicTheme> _themes = [];
    private readonly List<StrategicObjective> _objectives = [];
    private readonly List<StrategyMapCauseLink> _causeEffectLinks = [];

    private StrategyMap() { }

    public string MapCode { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string? TitleAm { get; private set; }
    public string VisionStatement { get; private set; } = string.Empty;
    public string? VisionStatementAm { get; private set; }
    public string MissionStatement { get; private set; } = string.Empty;
    public string? MissionStatementAm { get; private set; }
    public string PrimaryTheme { get; private set; } = string.Empty;
    public long OrgUnitId { get; private set; }
    public string CostCenter { get; private set; } = string.Empty;
    public OrgHierarchyLevel HierarchyLevel { get; private set; }
    public DateOnly FiscalYearFrom { get; private set; }
    public DateOnly FiscalYearTo { get; private set; }
    public SemiAnnualPeriod Period { get; private set; }
    public string? OwnerEmployeeId { get; private set; }
    public long? ParentStrategyMapId { get; private set; }
    public long? PlanningCycleId { get; private set; }
    public string? EthiopianYearLabel { get; private set; }
    public PlanWorkflowStatus PlanStatus { get; private set; } = PlanWorkflowStatus.Preparation;
    public bool IsActiveBlueprint { get; private set; } = true;

    public IReadOnlyCollection<StrategicTheme> Themes => _themes.AsReadOnly();
    public IReadOnlyCollection<StrategicObjective> Objectives => _objectives.AsReadOnly();
    public IReadOnlyCollection<StrategyMapCauseLink> CauseEffectLinks => _causeEffectLinks.AsReadOnly();

    public decimal TotalObjectiveWeight => Math.Round(_objectives.Where(o => o.Status == RecordStatus.Active).Sum(o => o.WeightPercent), 2);
    public bool CoversAllFourPerspectives => Enum.GetValues<PerspectiveKind>().All(k => _objectives.Any(o => o.Status == RecordStatus.Active && o.Perspective == k));

    public static Result<StrategyMap> Create(
        string mapCode,
        string title,
        string visionStatement,
        string missionStatement,
        string primaryTheme,
        long orgUnitId,
        string costCenter,
        OrgHierarchyLevel hierarchyLevel,
        FiscalYearRange fiscalYear,
        SemiAnnualPeriod period,
        string? ownerRawId = null,
        long? parentStrategyMapId = null,
        string createdBy = "SYSTEM")
    {
        if (string.IsNullOrWhiteSpace(mapCode) || string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(visionStatement))
            return Result<StrategyMap>.Failure("MapCode, Title, and VisionStatement are required.");

        if (orgUnitId <= 0)
            return Result<StrategyMap>.Failure("OrgUnitId must be positive.");

        string? ownerId = null;
        if (!string.IsNullOrWhiteSpace(ownerRawId))
        {
            var ownerRes = EmployeeId.Create(ownerRawId);
            if (ownerRes.IsFailure) return Result<StrategyMap>.Failure(ownerRes.Error!);
            ownerId = ownerRes.Value.Value;
        }

        return Result<StrategyMap>.Success(new StrategyMap
        {
            MapCode = mapCode.Trim().ToUpperInvariant(),
            Title = title.Trim(),
            VisionStatement = visionStatement.Trim(),
            MissionStatement = missionStatement.Trim(),
            PrimaryTheme = primaryTheme.Trim(),
            OrgUnitId = orgUnitId,
            CostCenter = costCenter.Trim().ToUpperInvariant(),
            HierarchyLevel = hierarchyLevel,
            FiscalYearFrom = fiscalYear.From,
            FiscalYearTo = fiscalYear.To,
            Period = period,
            OwnerEmployeeId = ownerId,
            ParentStrategyMapId = parentStrategyMapId,
            CreatedBy = createdBy
        });
    }

    public Result UpdateDetails(string title, string visionStatement, string missionStatement, string primaryTheme, bool isActiveBlueprint, string actorId)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(visionStatement))
            return Result.Failure("Title and VisionStatement are required.");

        Title = title.Trim();
        VisionStatement = visionStatement.Trim();
        MissionStatement = missionStatement.Trim();
        PrimaryTheme = primaryTheme.Trim();
        IsActiveBlueprint = isActiveBlueprint;
        TouchRevision(actorId);
        return Result.Success();
    }

    public Result UpdateFull(
        string title,
        string? titleAm,
        string visionStatement,
        string? visionStatementAm,
        string missionStatement,
        string? missionStatementAm,
        string primaryTheme,
        long orgUnitId,
        string costCenter,
        OrgHierarchyLevel hierarchyLevel,
        SemiAnnualPeriod period,
        string? ownerRawId,
        string? ethiopianYearLabel,
        PlanWorkflowStatus planStatus,
        bool isActiveBlueprint,
        string actorId)
    {
        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(visionStatement))
            return Result.Failure("Title and VisionStatement are required.");
        if (orgUnitId <= 0)
            return Result.Failure("OrgUnitId must be positive.");

        string? ownerId = null;
        if (!string.IsNullOrWhiteSpace(ownerRawId))
        {
            var ownerRes = EmployeeId.Create(ownerRawId);
            if (ownerRes.IsFailure) return Result.Failure(ownerRes.Error!);
            ownerId = ownerRes.Value.Value;
        }

        Title = title.Trim();
        TitleAm = titleAm?.Trim();
        VisionStatement = visionStatement.Trim();
        VisionStatementAm = visionStatementAm?.Trim();
        MissionStatement = missionStatement.Trim();
        MissionStatementAm = missionStatementAm?.Trim();
        PrimaryTheme = primaryTheme.Trim();
        OrgUnitId = orgUnitId;
        CostCenter = string.IsNullOrWhiteSpace(costCenter) ? CostCenter : costCenter.Trim().ToUpperInvariant();
        HierarchyLevel = hierarchyLevel;
        Period = period;
        OwnerEmployeeId = ownerId;
        EthiopianYearLabel = ethiopianYearLabel?.Trim();
        PlanStatus = planStatus;
        IsActiveBlueprint = isActiveBlueprint;
        TouchRevision(actorId);
        return Result.Success();
    }

    public void SetBilingualPlanContext(
        string? titleAm,
        string? visionAm,
        string? missionAm,
        long? planningCycleId,
        string? ethiopianYearLabel,
        PlanWorkflowStatus planStatus = PlanWorkflowStatus.Preparation)
    {
        TitleAm = titleAm?.Trim();
        VisionStatementAm = visionAm?.Trim();
        MissionStatementAm = missionAm?.Trim();
        PlanningCycleId = planningCycleId;
        EthiopianYearLabel = ethiopianYearLabel?.Trim();
        PlanStatus = planStatus;
    }

    public void Archive(string actorId)
    {
        Status = RecordStatus.Inactive;
        IsActiveBlueprint = false;
        TouchRevision(actorId);
    }

    public void Restore(string actorId)
    {
        Status = RecordStatus.Active;
        IsActiveBlueprint = true;
        TouchRevision(actorId);
    }

    public Result<StrategyMapCauseLink> AddCauseLink(long fromObjectiveId, long toObjectiveId, string? hypothesis, string actorId)
    {
        if (fromObjectiveId == toObjectiveId)
            return Result<StrategyMapCauseLink>.Failure("Cause and effect objectives cannot be identical.");

        if (_causeEffectLinks.Any(l => l.FromObjectiveId == fromObjectiveId && l.ToObjectiveId == toObjectiveId && l.Status == RecordStatus.Active))
            return Result<StrategyMapCauseLink>.Failure("This cause-and-effect link already exists on the Strategy Map.");

        var link = new StrategyMapCauseLink(Id, fromObjectiveId, toObjectiveId, hypothesis, actorId);
        _causeEffectLinks.Add(link);
        TouchRevision(actorId);
        return Result<StrategyMapCauseLink>.Success(link);
    }
}

public sealed class StrategyMapCauseLink : Entity<long>
{
    private StrategyMapCauseLink() { }
    internal StrategyMapCauseLink(long strategyMapId, long fromObjectiveId, long toObjectiveId, string? hypothesis, string actorId)
    {
        StrategyMapId = strategyMapId;
        FromObjectiveId = fromObjectiveId;
        ToObjectiveId = toObjectiveId;
        HypothesisNote = hypothesis?.Trim();
        CreatedBy = actorId;
    }

    public long StrategyMapId { get; private set; }
    public long FromObjectiveId { get; private set; }
    public long ToObjectiveId { get; private set; }
    public string? HypothesisNote { get; private set; }
}

public sealed class StrategicTheme : Entity<long>
{
    private StrategicTheme() { }
    public long StrategyMapId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public PerspectiveKind Perspective { get; private set; }
    public string? Description { get; private set; }

    public static Result<StrategicTheme> Create(long strategyMapId, string code, string title, PerspectiveKind perspective, string? description = null)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(title))
            return Result<StrategicTheme>.Failure("Theme code and title are required.");

        return Result<StrategicTheme>.Success(new StrategicTheme
        {
            StrategyMapId = strategyMapId,
            Code = code.Trim().ToUpperInvariant(),
            Title = title.Trim(),
            Perspective = perspective,
            Description = description?.Trim()
        });
    }
}

public sealed class StrategicObjective : AggregateRoot<long>
{
    private readonly List<ObjectiveCascadeLink> _childLinks = [];
    private readonly List<ObjectiveCascadeLink> _parentLinks = [];
    private readonly List<KpiInitiative> _initiatives = [];
    private readonly List<RiskIssue> _risks = [];

    private StrategicObjective() { }

    public long StrategyMapId { get; private set; }
    public long? ThemeId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string? TitleAm { get; private set; }
    public string? Description { get; private set; }
    public string? DescriptionAm { get; private set; }
    public PerspectiveKind Perspective { get; private set; }
    public long OrgUnitId { get; private set; }
    public OrgHierarchyLevel HierarchyLevel { get; private set; }
    public string? OwnerEmployeeId { get; private set; }
    public string? ResponsibleOwnerName { get; private set; }
    public bool IsSupportingObjective { get; private set; }
    public decimal WeightPercent { get; private set; }
    public decimal TargetScore { get; private set; } = 100.00m;
    public StrategicPriority Priority { get; private set; } = StrategicPriority.Medium;
    public DateOnly? StartDate { get; private set; }
    public DateOnly? EndDate { get; private set; }
    public ApprovalStatus ApprovalStatus { get; private set; } = ApprovalStatus.Draft;
    public string? ReviewedBy { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public string? ReviewerComments { get; private set; }

    public IReadOnlyCollection<ObjectiveCascadeLink> ChildLinks => _childLinks.AsReadOnly();
    public IReadOnlyCollection<ObjectiveCascadeLink> ParentLinks => _parentLinks.AsReadOnly();
    public IReadOnlyCollection<KpiInitiative> Initiatives => _initiatives.AsReadOnly();
    public IReadOnlyCollection<RiskIssue> Risks => _risks.AsReadOnly();

    public static Result<StrategicObjective> Create(
        long strategyMapId,
        long? themeId,
        string code,
        string title,
        PerspectiveKind perspective,
        long orgUnitId,
        OrgHierarchyLevel level,
        decimal weightPercent,
        string? ownerRawId = null,
        string? description = null,
        string createdBy = "SYSTEM",
        StrategicPriority priority = StrategicPriority.Medium,
        DateOnly? startDate = null,
        DateOnly? endDate = null)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(title))
            return Result<StrategicObjective>.Failure("Objective code and title are required.");

        if (weightPercent is < 0 or > 100)
            return Result<StrategicObjective>.Failure("Objective weight must be between 0 and 100.");

        if (startDate.HasValue && endDate.HasValue && endDate.Value < startDate.Value)
            return Result<StrategicObjective>.Failure("Objective end date cannot precede start date.");

        string? owner = null;
        if (!string.IsNullOrWhiteSpace(ownerRawId))
        {
            var res = EmployeeId.Create(ownerRawId);
            if (res.IsFailure) return Result<StrategicObjective>.Failure(res.Error!);
            owner = res.Value.Value;
        }

        return Result<StrategicObjective>.Success(new StrategicObjective
        {
            StrategyMapId = strategyMapId,
            ThemeId = themeId,
            Code = code.Trim().ToUpperInvariant(),
            Title = title.Trim(),
            Description = description?.Trim(),
            Perspective = perspective,
            OrgUnitId = orgUnitId,
            HierarchyLevel = level,
            WeightPercent = weightPercent,
            OwnerEmployeeId = owner,
            Priority = priority,
            StartDate = startDate,
            EndDate = endDate,
            CreatedBy = createdBy
        });
    }

    public Result Update(string title, PerspectiveKind perspective, decimal weightPercent, decimal targetScore, string? ownerRawId, string? description, string actorId)
    {
        if (string.IsNullOrWhiteSpace(title)) return Result.Failure("Objective title is required.");
        if (weightPercent is < 0 or > 100) return Result.Failure("Objective weight must be between 0 and 100.");

        if (!string.IsNullOrWhiteSpace(ownerRawId))
        {
            var res = EmployeeId.Create(ownerRawId);
            if (res.IsFailure) return Result.Failure(res.Error!);
            OwnerEmployeeId = res.Value.Value;
        }
        else
        {
            OwnerEmployeeId = null;
        }

        Title = title.Trim();
        Perspective = perspective;
        WeightPercent = weightPercent;
        TargetScore = targetScore;
        Description = description?.Trim();
        TouchRevision(actorId);
        return Result.Success();
    }

    public Result UpdateFull(
        long strategyMapId,
        string title,
        string? titleAm,
        PerspectiveKind perspective,
        long orgUnitId,
        OrgHierarchyLevel hierarchyLevel,
        decimal weightPercent,
        decimal targetScore,
        string? ownerRawId,
        string? responsibleOwnerName,
        string? description,
        string? descriptionAm,
        bool isSupportingObjective,
        string actorId,
        StrategicPriority? priority = null,
        DateOnly? startDate = null,
        DateOnly? endDate = null)
    {
        if (strategyMapId <= 0 || orgUnitId <= 0)
            return Result.Failure("StrategyMapId and OrgUnitId must be positive.");
        if (startDate.HasValue && endDate.HasValue && endDate.Value < startDate.Value)
            return Result.Failure("Objective end date cannot precede start date.");

        var baseRes = Update(title, perspective, weightPercent, targetScore, ownerRawId, description, actorId);
        if (baseRes.IsFailure) return baseRes;

        StrategyMapId = strategyMapId;
        OrgUnitId = orgUnitId;
        HierarchyLevel = hierarchyLevel;
        if (priority.HasValue) Priority = priority.Value;
        StartDate = startDate;
        EndDate = endDate;
        SetBilingualMetadata(titleAm, descriptionAm, responsibleOwnerName, isSupportingObjective);
        return Result.Success();
    }

    public Result SetScheduleAndPriority(StrategicPriority priority, DateOnly? startDate, DateOnly? endDate, string actorId)
    {
        if (startDate.HasValue && endDate.HasValue && endDate.Value < startDate.Value)
            return Result.Failure("Objective end date cannot precede start date.");

        Priority = priority;
        StartDate = startDate;
        EndDate = endDate;
        TouchRevision(actorId);
        return Result.Success();
    }

    public void Approve(string reviewerId, string? comments = null)
    {
        ApprovalStatus = ApprovalStatus.Approved;
        ReviewedBy = reviewerId;
        ReviewedAtUtc = DateTime.UtcNow;
        ReviewerComments = comments?.Trim();
        TouchRevision(reviewerId);
    }

    public void Reject(string reviewerId, string? comments = null)
    {
        ApprovalStatus = ApprovalStatus.Rejected;
        ReviewedBy = reviewerId;
        ReviewedAtUtc = DateTime.UtcNow;
        ReviewerComments = comments?.Trim();
        TouchRevision(reviewerId);
    }

    public void SetBilingualMetadata(string? titleAm, string? descriptionAm, string? responsibleOwnerName, bool isSupportingObjective = false)
    {
        TitleAm = titleAm?.Trim();
        DescriptionAm = descriptionAm?.Trim();
        ResponsibleOwnerName = responsibleOwnerName?.Trim();
        IsSupportingObjective = isSupportingObjective;
    }

    public Result ReassignTier(long newOrgUnitId, OrgHierarchyLevel newLevel, string actorId)
    {
        if (newOrgUnitId <= 0) return Result.Failure("Target OrgUnitId must be positive.");
        OrgUnitId = newOrgUnitId;
        HierarchyLevel = newLevel;
        TouchRevision(actorId);
        return Result.Success();
    }

    public void Archive(string actorId)
    {
        Status = RecordStatus.Inactive;
        TouchRevision(actorId);
    }

    public void Restore(string actorId)
    {
        Status = RecordStatus.Active;
        TouchRevision(actorId);
    }
}

public sealed class ObjectiveCascadeLink : AggregateRoot<long>
{
    private ObjectiveCascadeLink() { }

    public long ParentObjectiveId { get; private set; }
    public long ChildObjectiveId { get; private set; }
    public PerspectiveKind Perspective { get; private set; }
    public decimal ContributionWeightPercent { get; private set; }
    public string? AlignmentNotes { get; private set; }
    public bool InheritMeasurementRules { get; private set; } = true;
    public bool AllowLocalTargetOverride { get; private set; } = true;
    public CascadeApprovalStatus ApprovalStatus { get; private set; } = CascadeApprovalStatus.PendingApproval;
    public string? ApprovedBy { get; private set; }
    public DateTime? ApprovedAtUtc { get; private set; }
    public string? ReviewerComments { get; private set; }

    public static Result<ObjectiveCascadeLink> Create(
        StrategicObjective parent,
        StrategicObjective child,
        decimal contributionWeightPercent,
        string? notes,
        string actorId,
        bool enforceSamePerspective = true)
    {
        // Unsaved objectives both carry Id=0; only compare persisted identities here.
        if (parent.Id != 0 && parent.Id == child.Id)
            return Result<ObjectiveCascadeLink>.Failure("An objective cannot cascade to itself.");

        if (enforceSamePerspective && parent.Perspective != child.Perspective)
            return Result<ObjectiveCascadeLink>.Failure($"Four-perspective cascading rule: parent ({parent.Perspective}) and child ({child.Perspective}) must share the same BSC perspective.");

        if (child.HierarchyLevel <= parent.HierarchyLevel)
            return Result<ObjectiveCascadeLink>.Failure("Subordinate objective must belong to a lower organizational tier than its parent.");

        if (contributionWeightPercent is <= 0 or > 100)
            return Result<ObjectiveCascadeLink>.Failure("Contribution weight must be between 0 (exclusive) and 100.");

        var link = new ObjectiveCascadeLink
        {
            ParentObjectiveId = parent.Id,
            ChildObjectiveId = child.Id,
            Perspective = parent.Perspective,
            ContributionWeightPercent = contributionWeightPercent,
            AlignmentNotes = notes?.Trim(),
            CreatedBy = actorId
        };
        link.RaiseDomainEvent(new ObjectiveCascadedDomainEvent(parent.Id, child.Id, contributionWeightPercent));
        return Result<ObjectiveCascadeLink>.Success(link);
    }

    public Result Review(bool approve, string reviewerId, string? comments)
    {
        ApprovalStatus = approve ? CascadeApprovalStatus.Approved : CascadeApprovalStatus.Rejected;
        ApprovedBy = reviewerId;
        ApprovedAtUtc = DateTime.UtcNow;
        ReviewerComments = comments?.Trim();
        TouchRevision(reviewerId);
        RaiseDomainEvent(new CascadeLinkReviewedDomainEvent(Id, ApprovalStatus, reviewerId));
        return Result.Success();
    }
}

public enum InitiativeStatus { Planned = 1, InProgress = 2, Completed = 3, Delayed = 4, Cancelled = 5 }
public enum RiskSeverity { Low = 1, Medium = 2, High = 3, Critical = 4 }
public enum RiskStatus { Open = 1, Mitigating = 2, Closed = 3 }

public sealed class KpiInitiative : AggregateRoot<long>
{
    private readonly List<ActionPlanItem> _actionPlans = [];
    private KpiInitiative() { }

    public long ObjectiveId { get; private set; }
    public long? ResponsibleOrgUnitId { get; private set; }
    public string Code { get; private set; } = string.Empty;
    public string Title { get; private set; } = string.Empty;
    public string? TitleAm { get; private set; }
    public string? Description { get; private set; }
    public string? OwnerEmployeeId { get; private set; }
    public string? ResponsibleOwnerName { get; private set; }
    public decimal BudgetAmount { get; private set; }
    public DateOnly StartDate { get; private set; }
    public DateOnly DueDate { get; private set; }
    public decimal ProgressPercent { get; private set; }
    public InitiativeStatus InitiativeStatus { get; private set; } = InitiativeStatus.Planned;
    public StrategicPriority Priority { get; private set; } = StrategicPriority.Medium;
    public ApprovalStatus ApprovalStatus { get; private set; } = ApprovalStatus.Draft;
    public string? ReviewedBy { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public string? ReviewerComments { get; private set; }

    public IReadOnlyCollection<ActionPlanItem> ActionPlans => _actionPlans.AsReadOnly();

    public static Result<KpiInitiative> Create(
        long objectiveId,
        string code,
        string title,
        DateOnly startDate,
        DateOnly dueDate,
        decimal budgetAmount,
        string? ownerRawId,
        string? description = null,
        long? responsibleOrgUnitId = null,
        StrategicPriority priority = StrategicPriority.Medium,
        InitiativeStatus status = InitiativeStatus.Planned)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(title))
            return Result<KpiInitiative>.Failure("Initiative code and title are required.");
        if (dueDate < startDate)
            return Result<KpiInitiative>.Failure("Initiative due date cannot precede start date.");

        string? normalizedOwner = null;
        if (!string.IsNullOrWhiteSpace(ownerRawId))
        {
            var ownerRes = EmployeeId.Create(ownerRawId);
            if (ownerRes.IsFailure) return Result<KpiInitiative>.Failure(ownerRes.Error!);
            normalizedOwner = ownerRes.Value.Value;
        }

        return Result<KpiInitiative>.Success(new KpiInitiative
        {
            ObjectiveId = objectiveId,
            ResponsibleOrgUnitId = responsibleOrgUnitId,
            Code = code.Trim().ToUpperInvariant(),
            Title = title.Trim(),
            Description = description?.Trim(),
            StartDate = startDate,
            DueDate = dueDate,
            BudgetAmount = budgetAmount,
            OwnerEmployeeId = normalizedOwner,
            Priority = priority,
            InitiativeStatus = status
        });
    }

    public Result UpdateProgress(string title, decimal progressPercent, InitiativeStatus status, decimal budgetAmount, string actorId)
    {
        if (string.IsNullOrWhiteSpace(title)) return Result.Failure("Initiative title is required.");
        if (progressPercent is < 0 or > 100) return Result.Failure("Progress must be between 0 and 100.");
        Title = title.Trim();
        ProgressPercent = progressPercent;
        InitiativeStatus = status;
        BudgetAmount = budgetAmount;
        TouchRevision(actorId);
        return Result.Success();
    }

    public Result UpdateFull(
        long objectiveId,
        string title,
        string? titleAm,
        DateOnly startDate,
        DateOnly dueDate,
        decimal budgetAmount,
        decimal progressPercent,
        InitiativeStatus status,
        string? ownerRawId,
        string? responsibleOwnerName,
        string? description,
        string actorId,
        long? responsibleOrgUnitId = null,
        StrategicPriority? priority = null)
    {
        if (objectiveId <= 0) return Result.Failure("Target ObjectiveId must be positive.");
        if (string.IsNullOrWhiteSpace(title)) return Result.Failure("Initiative title is required.");
        if (dueDate < startDate) return Result.Failure("Initiative due date cannot precede start date.");
        if (progressPercent is < 0 or > 100) return Result.Failure("Progress must be between 0 and 100.");

        string? normalizedOwner = null;
        if (!string.IsNullOrWhiteSpace(ownerRawId))
        {
            var ownerRes = EmployeeId.Create(ownerRawId);
            if (ownerRes.IsFailure) return Result.Failure(ownerRes.Error!);
            normalizedOwner = ownerRes.Value.Value;
        }

        ObjectiveId = objectiveId;
        ResponsibleOrgUnitId = responsibleOrgUnitId;
        Title = title.Trim();
        TitleAm = titleAm?.Trim();
        StartDate = startDate;
        DueDate = dueDate;
        BudgetAmount = budgetAmount;
        ProgressPercent = progressPercent;
        InitiativeStatus = status;
        if (priority.HasValue) Priority = priority.Value;
        OwnerEmployeeId = normalizedOwner;
        ResponsibleOwnerName = responsibleOwnerName?.Trim();
        Description = description?.Trim();
        TouchRevision(actorId);
        return Result.Success();
    }

    public void Approve(string reviewerId, string? comments = null)
    {
        ApprovalStatus = ApprovalStatus.Approved;
        ReviewedBy = reviewerId;
        ReviewedAtUtc = DateTime.UtcNow;
        ReviewerComments = comments?.Trim();
        TouchRevision(reviewerId);
    }

    public void Reject(string reviewerId, string? comments = null)
    {
        ApprovalStatus = ApprovalStatus.Rejected;
        ReviewedBy = reviewerId;
        ReviewedAtUtc = DateTime.UtcNow;
        ReviewerComments = comments?.Trim();
        TouchRevision(reviewerId);
    }

    public void SetBilingualOwner(string? titleAm, string? responsibleOwnerName)
    {
        TitleAm = titleAm?.Trim();
        ResponsibleOwnerName = responsibleOwnerName?.Trim();
    }

    public Result ReassignObjective(long newObjectiveId, string actorId)
    {
        if (newObjectiveId <= 0) return Result.Failure("Target ObjectiveId must be positive.");
        ObjectiveId = newObjectiveId;
        TouchRevision(actorId);
        return Result.Success();
    }

    public void Archive(string actorId)
    {
        Status = RecordStatus.Inactive;
        TouchRevision(actorId);
    }

    public void Restore(string actorId)
    {
        Status = RecordStatus.Active;
        TouchRevision(actorId);
    }
}

public sealed class ActionPlanItem : Entity<long>
{
    private ActionPlanItem() { }
    public long InitiativeId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? AssigneeEmployeeId { get; private set; }
    public DateOnly DueDate { get; private set; }
    public ActionPlanStatus ActionStatus { get; private set; } = ActionPlanStatus.NotStarted;
    public string? DeliverableNotes { get; private set; }

    public static Result<ActionPlanItem> Create(long initiativeId, string title, string? assigneeId, DateOnly dueDate, string? notes)
    {
        if (string.IsNullOrWhiteSpace(title)) return Result<ActionPlanItem>.Failure("Action plan title is required.");
        return Result<ActionPlanItem>.Success(new ActionPlanItem
        {
            InitiativeId = initiativeId,
            Title = title.Trim(),
            AssigneeEmployeeId = assigneeId,
            DueDate = dueDate,
            DeliverableNotes = notes?.Trim()
        });
    }

    public void UpdateStatus(ActionPlanStatus status, string? notes, string actorId)
    {
        ActionStatus = status;
        DeliverableNotes = notes?.Trim();
        TouchRevision(actorId);
    }

    public Result UpdateDetails(string title, string? assigneeId, DateOnly dueDate, ActionPlanStatus status, string? notes, string actorId)
    {
        if (string.IsNullOrWhiteSpace(title)) return Result.Failure("Action plan title is required.");
        Title = title.Trim();
        AssigneeEmployeeId = string.IsNullOrWhiteSpace(assigneeId) ? null : assigneeId.Trim();
        DueDate = dueDate;
        ActionStatus = status;
        DeliverableNotes = notes?.Trim();
        TouchRevision(actorId);
        return Result.Success();
    }
}

public sealed class RiskIssue : AggregateRoot<long>
{
    private RiskIssue() { }
    public long ObjectiveId { get; private set; }
    public string Title { get; private set; } = string.Empty;
    public string? MitigationPlan { get; private set; }
    public string? CorrectiveAction { get; private set; }
    public RiskSeverity Severity { get; private set; } = RiskSeverity.Medium;
    public RiskStatus RiskStatus { get; private set; } = RiskStatus.Open;
    public string? OwnerEmployeeId { get; private set; }

    public static RiskIssue Create(long objectiveId, string title, RiskSeverity severity, string? mitigationPlan, string? correctiveAction, string? ownerRawId) =>
        new()
        {
            ObjectiveId = objectiveId,
            Title = title.Trim(),
            Severity = severity,
            MitigationPlan = mitigationPlan?.Trim(),
            CorrectiveAction = correctiveAction?.Trim(),
            OwnerEmployeeId = ownerRawId
        };

    public void UpdateMitigation(RiskSeverity severity, RiskStatus status, string? mitigationPlan, string? correctiveAction, string actorId)
    {
        Severity = severity;
        RiskStatus = status;
        MitigationPlan = mitigationPlan?.Trim();
        CorrectiveAction = correctiveAction?.Trim();
        TouchRevision(actorId);
    }

    public Result UpdateFull(long objectiveId, string title, RiskSeverity severity, RiskStatus status, string? mitigationPlan, string? correctiveAction, string? ownerRawId, string actorId)
    {
        if (objectiveId <= 0) return Result.Failure("ObjectiveId must be positive.");
        if (string.IsNullOrWhiteSpace(title)) return Result.Failure("Risk title is required.");
        ObjectiveId = objectiveId;
        Title = title.Trim();
        Severity = severity;
        RiskStatus = status;
        MitigationPlan = mitigationPlan?.Trim();
        CorrectiveAction = correctiveAction?.Trim();
        OwnerEmployeeId = string.IsNullOrWhiteSpace(ownerRawId) ? null : ownerRawId.Trim();
        TouchRevision(actorId);
        return Result.Success();
    }

    public void Archive(string actorId)
    {
        Status = RecordStatus.Inactive;
        TouchRevision(actorId);
    }
}
