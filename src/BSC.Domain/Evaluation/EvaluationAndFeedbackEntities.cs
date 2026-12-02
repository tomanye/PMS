using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.Evaluation;

public enum EvaluationWorkflowStatus
{
    Draft = 1,
    SelfAssessed = 2,
    PendingEmployeeAgreement = 3,
    EmployeeAgreed = 4,
    EmployeeDisagreed = 5,
    SecondLineApproved = 6,
    RevertedByHr = 7
}

public enum PerformanceBucket207010
{
    Top20 = 1,
    Middle70 = 2,
    Bottom10 = 3
}

public enum RaterCategory
{
    Supervisor = 1,
    Subordinate = 2,
    Peer = 3,
    InternalCustomer = 4,
    ExternalStakeholder = 5,
    Self = 6
}

public enum FeedbackCycleStatus { Active = 1, Closed = 2 }

public sealed class PerformanceEvaluation : AggregateRoot<long>
{
    private PerformanceEvaluation() { }

    public string EmployeeId { get; private set; } = string.Empty;
    public long OrgUnitId { get; private set; }
    public long ReportingPeriodId { get; private set; }
    public EvaluationWorkflowStatus WorkflowStatus { get; private set; } = EvaluationWorkflowStatus.Draft;
    public decimal KpiCompositePercent { get; private set; }
    public decimal CompetencyScoreOutOf5 { get; private set; }
    public decimal FinalScoreOutOf5 { get; private set; }
    public decimal ProratedWeightFactor { get; private set; } = 1.0000m;
    public PerformanceBucket207010 Bucket207010 { get; private set; } = PerformanceBucket207010.Middle70;
    public bool IsLockedApproved { get; private set; }
    public string? SupervisorId { get; private set; }
    public string? SecondLineApproverId { get; private set; }
    public DateTime? ApprovedAtUtc { get; private set; }
    public string? DevelopmentPlanNotes { get; private set; }

    public static Result<PerformanceEvaluation> Create(
        string rawEmployeeId,
        long orgUnitId,
        long reportingPeriodId,
        decimal kpiCompositePercent,
        decimal competencyScoreOutOf5,
        decimal proratedWeightFactor = 1.0000m)
    {
        var emp = Shared.EmployeeId.Create(rawEmployeeId);
        if (emp.IsFailure) return Result<PerformanceEvaluation>.Failure(emp.Error!);

        var kpiScoreOutOf5 = Math.Clamp(kpiCompositePercent / 25.0m, 1.00m, 5.00m);
        var finalScore = Math.Round((kpiScoreOutOf5 * 0.70m) + (Math.Clamp(competencyScoreOutOf5, 1m, 5m) * 0.30m), 2);
        var bucket = finalScore >= 4.00m ? PerformanceBucket207010.Top20
            : finalScore < 2.50m ? PerformanceBucket207010.Bottom10
            : PerformanceBucket207010.Middle70;

        return Result<PerformanceEvaluation>.Success(new PerformanceEvaluation
        {
            EmployeeId = emp.Value.Value,
            OrgUnitId = orgUnitId,
            ReportingPeriodId = reportingPeriodId,
            KpiCompositePercent = kpiCompositePercent,
            CompetencyScoreOutOf5 = competencyScoreOutOf5,
            FinalScoreOutOf5 = finalScore,
            ProratedWeightFactor = Math.Clamp(proratedWeightFactor, 0.0000m, 1.0000m),
            Bucket207010 = bucket
        });
    }

    public Result ApproveAndLock(string secondLineApproverId)
    {
        if (IsLockedApproved) return Result.Failure("Evaluation is already approved and locked.");
        WorkflowStatus = EvaluationWorkflowStatus.SecondLineApproved;
        SecondLineApproverId = secondLineApproverId;
        ApprovedAtUtc = DateTime.UtcNow;
        IsLockedApproved = true;
        TouchRevision(secondLineApproverId);
        return Result.Success();
    }

    /// <summary>Applies a calibration adjustment with full traceability (used by calibration sessions).</summary>
    public Result ApplyCalibratedScore(decimal adjustedScoreOutOf5, string actorId)
    {
        if (IsLockedApproved)
            return Result.Failure("A locked evaluation cannot be recalibrated.");
        if (adjustedScoreOutOf5 is < 1m or > 5m)
            return Result.Failure("Calibrated scores must stay within the 1-5 rating scale.");
        FinalScoreOutOf5 = decimal.Round(adjustedScoreOutOf5, 2);
        TouchRevision(actorId);
        return Result.Success();
    }

    public Result RevertByHr(string hrActorId, string reason)
    {
        if (string.IsNullOrWhiteSpace(reason)) return Result.Failure("HR reversion requires a documented reason.");
        IsLockedApproved = false;
        WorkflowStatus = EvaluationWorkflowStatus.RevertedByHr;
        DevelopmentPlanNotes = $"[HR REVERT by {hrActorId}]: {reason.Trim()}";
        TouchRevision(hrActorId);
        return Result.Success();
    }
}

public static class Weighted360Calculator
{
    public static readonly IReadOnlyDictionary<RaterCategory, decimal> DefaultCategoryWeights =
        new Dictionary<RaterCategory, decimal>
        {
            [RaterCategory.Supervisor] = 0.30m,
            [RaterCategory.Subordinate] = 0.20m,
            [RaterCategory.Peer] = 0.20m,
            [RaterCategory.InternalCustomer] = 0.15m,
            [RaterCategory.ExternalStakeholder] = 0.10m,
            [RaterCategory.Self] = 0.05m
        };

    public static decimal ComputeWeightedComposite(IEnumerable<(RaterCategory Category, decimal AverageScore)> categoryAverages)
    {
        var active = categoryAverages.ToList();
        if (active.Count == 0) return 0.00m;

        decimal weightedSum = 0m;
        decimal weightTotal = 0m;
        foreach (var (cat, avg) in active)
        {
            var w = DefaultCategoryWeights.GetValueOrDefault(cat, 0.10m);
            weightedSum += avg * w;
            weightTotal += w;
        }
        return weightTotal == 0m ? 0.00m : Math.Round(weightedSum / weightTotal, 2);
    }
}

public sealed class Feedback360Cycle : AggregateRoot<long>
{
    private readonly List<Feedback360Invitation> _invitations = [];
    private Feedback360Cycle() { }

    public string Name { get; private set; } = string.Empty;
    public string SubjectEmployeeId { get; private set; } = string.Empty;
    public string FiscalYearLabel { get; private set; } = string.Empty;
    public DateTime OpensAtUtc { get; private set; }
    public DateTime ClosesAtUtc { get; private set; }
    public bool IsAnonymous { get; private set; } = true;
    public FeedbackCycleStatus CycleStatus { get; private set; } = FeedbackCycleStatus.Active;
    public decimal? WeightedComposite { get; private set; }
    public IReadOnlyCollection<Feedback360Invitation> Invitations => _invitations.AsReadOnly();

    public static Result<Feedback360Cycle> Create(string name, string subjectRawId, string fyLabel, DateTime opensUtc, DateTime closesUtc, bool isAnonymous = true)
    {
        var emp = EmployeeId.Create(subjectRawId);
        if (emp.IsFailure) return Result<Feedback360Cycle>.Failure(emp.Error!);
        if (closesUtc <= opensUtc) return Result<Feedback360Cycle>.Failure("360 cycle ClosesAtUtc must follow OpensAtUtc.");

        return Result<Feedback360Cycle>.Success(new Feedback360Cycle
        {
            Name = name.Trim(),
            SubjectEmployeeId = emp.Value.Value,
            FiscalYearLabel = fyLabel,
            OpensAtUtc = opensUtc,
            ClosesAtUtc = closesUtc,
            IsAnonymous = isAnonymous
        });
    }

    public Feedback360Invitation AddInvitation(string? raterEmployeeId, string raterEmail, RaterCategory category)
    {
        var inv = Feedback360Invitation.Create(Id, raterEmployeeId, raterEmail, category);
        _invitations.Add(inv);
        return inv;
    }

    public void RecalculateComposite()
    {
        var grouped = _invitations
            .Where(i => i.SubmittedAtUtc.HasValue && i.OverallScore.HasValue)
            .GroupBy(i => i.RaterCategory)
            .Select(g => (g.Key, g.Average(x => x.OverallScore!.Value)));
        WeightedComposite = Weighted360Calculator.ComputeWeightedComposite(grouped);
    }
}

public sealed class Feedback360Invitation : Entity<long>
{
    private Feedback360Invitation() { }
    public long CycleId { get; private set; }
    public string? RaterEmployeeId { get; private set; }
    public string RaterEmail { get; private set; } = string.Empty;
    public RaterCategory RaterCategory { get; private set; }
    public Guid InviteToken { get; private set; } = Guid.NewGuid();
    public DateTime? SubmittedAtUtc { get; private set; }
    public decimal? OverallScore { get; private set; }
    public string? Comments { get; private set; }

    internal static Feedback360Invitation Create(long cycleId, string? raterEmployeeId, string raterEmail, RaterCategory category) =>
        new()
        {
            CycleId = cycleId,
            RaterEmployeeId = raterEmployeeId,
            RaterEmail = raterEmail.Trim().ToLowerInvariant(),
            RaterCategory = category
        };

    public Result SubmitFeedback(decimal scoreOutOf5, string? comments)
    {
        if (SubmittedAtUtc.HasValue) return Result.Failure("Feedback has already been submitted for this invitation.");
        if (scoreOutOf5 is < 1 or > 5) return Result.Failure("360 feedback score must be between 1.00 and 5.00.");
        OverallScore = Math.Round(scoreOutOf5, 2);
        Comments = comments?.Trim();
        SubmittedAtUtc = DateTime.UtcNow;
        return Result.Success();
    }
}
