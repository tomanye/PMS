using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.Scorecard;

public sealed class PerspectiveWeightConfig : AggregateRoot<long>
{
    private PerspectiveWeightConfig() { }

    public long StrategyMapId { get; private set; }
    public long? OrgUnitId { get; private set; }
    public PerspectiveKind Perspective { get; private set; }
    public string AmharicName { get; private set; } = string.Empty;
    public string EnglishName { get; private set; } = string.Empty;
    public decimal WeightPercent { get; private set; }
    public bool AllowLocalOverride { get; private set; } = true;
    public decimal MinGovernanceWeightPercent { get; private set; } = 10m;
    public decimal MaxGovernanceWeightPercent { get; private set; } = 60m;

    public static Result<PerspectiveWeightConfig> Create(
        long strategyMapId,
        long? orgUnitId,
        PerspectiveKind perspective,
        decimal? weightPercent = null,
        bool allowLocalOverride = true,
        string actorId = "SYSTEM")
    {
        if (strategyMapId <= 0)
            return Result<PerspectiveWeightConfig>.Failure("StrategyMapId must be positive.");

        var meta = BscBilingualCatalog.Perspectives[perspective];
        var w = weightPercent ?? meta.DefaultWeightPercent;
        if (w is <= 0 or > 100)
            return Result<PerspectiveWeightConfig>.Failure("Perspective weight must be > 0 and <= 100.");

        return Result<PerspectiveWeightConfig>.Success(new PerspectiveWeightConfig
        {
            StrategyMapId = strategyMapId,
            OrgUnitId = orgUnitId,
            Perspective = perspective,
            AmharicName = meta.AmharicName,
            EnglishName = meta.EnglishName,
            WeightPercent = w,
            AllowLocalOverride = allowLocalOverride,
            CreatedBy = actorId
        });
    }

    public Result UpdateWeight(decimal newWeight, string actorId)
    {
        if (!AllowLocalOverride)
            return Result.Failure($"Local weight adjustment is locked by corporate governance for {EnglishName}.");

        if (newWeight < MinGovernanceWeightPercent || newWeight > MaxGovernanceWeightPercent)
            return Result.Failure($"Weight {newWeight}% falls outside governance range ({MinGovernanceWeightPercent}%–{MaxGovernanceWeightPercent}%).");

        WeightPercent = newWeight;
        TouchRevision(actorId);
        return Result.Success();
    }

    public static Result ValidateTotalWeights(IEnumerable<PerspectiveWeightConfig> configs)
    {
        var list = configs.Where(c => c.Status == RecordStatus.Active).ToList();
        if (list.Count != 4)
            return Result.Failure("All four balanced scorecard perspectives must be configured.");

        var total = Math.Round(list.Sum(c => c.WeightPercent), 2);
        return total == 100.00m
            ? Result.Success()
            : Result.Failure($"Total perspective weight must equal 100.00%, current sum is {total:F2}%.");
    }
}

public sealed class PlanningCycle : AggregateRoot<long>
{
    private readonly List<PlanVersionSnapshot> _versionSnapshots = [];
    private PlanningCycle() { }

    public string CycleCode { get; private set; } = string.Empty;
    public string TitleAm { get; private set; } = string.Empty;
    public string TitleEn { get; private set; } = string.Empty;
    public string EthiopianYearLabel { get; private set; } = "EC 2017-2018 (Plan 2019)";
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public bool IsMultiYear { get; private set; }
    public int CurrentVersionNumber { get; private set; } = 1;
    public PlanWorkflowStatus WorkflowStatus { get; private set; } = PlanWorkflowStatus.Preparation;
    public string? ReviewedBy { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public string? ApprovedBy { get; private set; }
    public DateTime? ApprovedAtUtc { get; private set; }
    public DateTime? PublishedAtUtc { get; private set; }

    public IReadOnlyCollection<PlanVersionSnapshot> VersionSnapshots => _versionSnapshots.AsReadOnly();

    public static Result<PlanningCycle> Create(
        string cycleCode,
        string titleAm,
        string titleEn,
        string ethiopianYearLabel,
        DateOnly startDate,
        DateOnly endDate,
        bool isMultiYear = false,
        string actorId = "SYSTEM")
    {
        if (string.IsNullOrWhiteSpace(cycleCode) || string.IsNullOrWhiteSpace(titleEn))
            return Result<PlanningCycle>.Failure("CycleCode and Title are required.");
        if (endDate < startDate)
            return Result<PlanningCycle>.Failure("Planning cycle EndDate cannot precede StartDate.");

        return Result<PlanningCycle>.Success(new PlanningCycle
        {
            CycleCode = cycleCode.Trim().ToUpperInvariant(),
            TitleAm = string.IsNullOrWhiteSpace(titleAm) ? titleEn.Trim() : titleAm.Trim(),
            TitleEn = titleEn.Trim(),
            EthiopianYearLabel = ethiopianYearLabel.Trim(),
            StartDate = startDate,
            EndDate = endDate,
            IsMultiYear = isMultiYear,
            CreatedBy = actorId
        });
    }

    public Result TransitionTo(PlanWorkflowStatus targetStatus, string actorId, string? snapshotJson = null, string? changeNote = null)
    {
        var allowed = (WorkflowStatus, targetStatus) switch
        {
            (PlanWorkflowStatus.Preparation, PlanWorkflowStatus.InReview) => true,
            (PlanWorkflowStatus.InReview, PlanWorkflowStatus.Preparation) => true,
            (PlanWorkflowStatus.InReview, PlanWorkflowStatus.Approved) => true,
            (PlanWorkflowStatus.Approved, PlanWorkflowStatus.Published) => true,
            (PlanWorkflowStatus.Published, PlanWorkflowStatus.Preparation) => true,
            (PlanWorkflowStatus.Published, PlanWorkflowStatus.Archived) => true,
            _ => false
        };

        if (!allowed)
            return Result.Failure($"Invalid workflow transition from {WorkflowStatus} to {targetStatus}.");

        WorkflowStatus = targetStatus;
        if (targetStatus == PlanWorkflowStatus.InReview)
        {
            ReviewedBy = actorId;
            ReviewedAtUtc = DateTime.UtcNow;
        }
        else if (targetStatus == PlanWorkflowStatus.Approved)
        {
            ApprovedBy = actorId;
            ApprovedAtUtc = DateTime.UtcNow;
        }
        else if (targetStatus == PlanWorkflowStatus.Published)
        {
            PublishedAtUtc = DateTime.UtcNow;
            CurrentVersionNumber++;
            _versionSnapshots.Add(new PlanVersionSnapshot(Id, CurrentVersionNumber, changeNote ?? "Plan Published", snapshotJson ?? "{}", actorId));
        }
        else if (targetStatus == PlanWorkflowStatus.Preparation && !string.IsNullOrWhiteSpace(snapshotJson))
        {
            CurrentVersionNumber++;
            _versionSnapshots.Add(new PlanVersionSnapshot(Id, CurrentVersionNumber, changeNote ?? "Reopened for Revision", snapshotJson, actorId));
        }

        TouchRevision(actorId);
        return Result.Success();
    }
}

public sealed class PlanVersionSnapshot : Entity<long>
{
    private PlanVersionSnapshot() { }

    internal PlanVersionSnapshot(long planningCycleId, int versionNumber, string changeSummary, string payloadJson, string actorId)
    {
        PlanningCycleId = planningCycleId;
        VersionNumber = versionNumber;
        ChangeSummary = changeSummary;
        PayloadJson = payloadJson;
        CreatedBy = actorId;
    }

    public long PlanningCycleId { get; private set; }
    public int VersionNumber { get; private set; }
    public string ChangeSummary { get; private set; } = string.Empty;
    public string PayloadJson { get; private set; } = "{}";
}

/// <summary>
/// Captures the exact Ethiopian Calendar quarterly cadence from Plan 2019 (2).xlsx:
/// Baseline (መነሻ), Q1 (ሐ/ነ/መ), Q2 (ጥ/ሕ/ታ), Q3 (ጥ/የ/መ), Q4 (ሚ/ግ/ሰ),
/// Half-Year Cumulative, Annual Target, and actuals/numerators/denominators.
/// </summary>
public sealed class KpiQuarterlyTarget : AggregateRoot<long>
{
    private KpiQuarterlyTarget() { }

    public long KpiDefinitionId { get; private set; }
    public string PlanYearLabel { get; private set; } = "2019 EC";
    public decimal BaselineValue { get; private set; }
    public decimal Q1Target { get; private set; } // ሐ/ነ/መ
    public decimal Q2Target { get; private set; } // ጥ/ሕ/ታ
    public decimal Q3Target { get; private set; } // ጥ/የ/መ
    public decimal Q4Target { get; private set; } // ሚ/ግ/ሰ
    public decimal HalfYearCumulativeTarget { get; private set; }
    public decimal AnnualTarget { get; private set; }
    public string? ResponsibleOwnerName { get; private set; }

    public decimal? Q1Actual { get; private set; }
    public decimal? Q2Actual { get; private set; }
    public decimal? Q3Actual { get; private set; }
    public decimal? Q4Actual { get; private set; }
    public decimal? Q1Numerator { get; private set; }
    public decimal? Q1Denominator { get; private set; }
    public decimal? Q2Numerator { get; private set; }
    public decimal? Q2Denominator { get; private set; }
    public decimal? Q3Numerator { get; private set; }
    public decimal? Q3Denominator { get; private set; }
    public decimal? Q4Numerator { get; private set; }
    public decimal? Q4Denominator { get; private set; }

    public static Result<KpiQuarterlyTarget> Create(
        long kpiDefinitionId,
        string planYearLabel,
        decimal baselineValue,
        decimal q1Target,
        decimal q2Target,
        decimal q3Target,
        decimal q4Target,
        decimal halfYearCumulativeTarget,
        decimal annualTarget,
        string? responsibleOwnerName,
        string actorId = "SYSTEM")
    {
        if (kpiDefinitionId <= 0)
            return Result<KpiQuarterlyTarget>.Failure("KpiDefinitionId must be positive.");

        return Result<KpiQuarterlyTarget>.Success(new KpiQuarterlyTarget
        {
            KpiDefinitionId = kpiDefinitionId,
            PlanYearLabel = string.IsNullOrWhiteSpace(planYearLabel) ? "2019 EC" : planYearLabel.Trim(),
            BaselineValue = baselineValue,
            Q1Target = q1Target,
            Q2Target = q2Target,
            Q3Target = q3Target,
            Q4Target = q4Target,
            HalfYearCumulativeTarget = halfYearCumulativeTarget,
            AnnualTarget = annualTarget,
            ResponsibleOwnerName = responsibleOwnerName?.Trim(),
            CreatedBy = actorId
        });
    }

    public void UpdateTargets(
        decimal baselineValue,
        decimal q1Target,
        decimal q2Target,
        decimal q3Target,
        decimal q4Target,
        decimal halfYearCumulativeTarget,
        decimal annualTarget,
        string? responsibleOwnerName,
        string actorId)
    {
        BaselineValue = baselineValue;
        Q1Target = q1Target;
        Q2Target = q2Target;
        Q3Target = q3Target;
        Q4Target = q4Target;
        HalfYearCumulativeTarget = halfYearCumulativeTarget;
        AnnualTarget = annualTarget;
        ResponsibleOwnerName = responsibleOwnerName?.Trim();
        TouchRevision(actorId);
    }

    public Result RecordQuarterActual(int quarter, decimal? actual, decimal? numerator, decimal? denominator, string actorId)
    {
        if (quarter is < 1 or > 4)
            return Result.Failure("Quarter must be 1 (ሐ/ነ/መ), 2 (ጥ/ሕ/ታ), 3 (ጥ/የ/መ), or 4 (ሚ/ግ/ሰ).");

        switch (quarter)
        {
            case 1: Q1Actual = actual; Q1Numerator = numerator; Q1Denominator = denominator; break;
            case 2: Q2Actual = actual; Q2Numerator = numerator; Q2Denominator = denominator; break;
            case 3: Q3Actual = actual; Q3Numerator = numerator; Q3Denominator = denominator; break;
            case 4: Q4Actual = actual; Q4Numerator = numerator; Q4Denominator = denominator; break;
        }
        TouchRevision(actorId);
        return Result.Success();
    }
}

public sealed class KpiDefinitionVersion : Entity<long>
{
    private KpiDefinitionVersion() { }

    public long KpiDefinitionId { get; private set; }
    public int VersionNumber { get; private set; }
    public KpiMeasurementType MeasurementType { get; private set; }
    public KpiPolarity Polarity { get; private set; }
    public decimal WeightPercent { get; private set; }
    public decimal AnnualTargetValue { get; private set; }
    public string? FormulaExpression { get; private set; }
    public string? ChangeReason { get; private set; }

    public static KpiDefinitionVersion Capture(KpiDefinition kpi, string? changeReason, string actorId) =>
        new()
        {
            KpiDefinitionId = kpi.Id,
            VersionNumber = kpi.VersionNumber,
            MeasurementType = kpi.MeasurementType,
            Polarity = kpi.Polarity,
            WeightPercent = kpi.WeightPercent,
            AnnualTargetValue = kpi.AnnualTargetValue,
            FormulaExpression = kpi.FormulaExpression,
            ChangeReason = changeReason?.Trim(),
            CreatedBy = actorId
        };
}

public sealed class PlanImportBatch : AggregateRoot<long>
{
    private readonly List<PlanImportRowLog> _rows = [];
    private PlanImportBatch() { }

    public string FileName { get; private set; } = string.Empty;
    public string SheetName { get; private set; } = "2019 plan";
    public long StrategyMapId { get; private set; }
    public int ParsedRowCount { get; private set; }
    public int ImportedObjectivesCount { get; private set; }
    public int ImportedKpisCount { get; private set; }
    public int ImportedInitiativesCount { get; private set; }
    public int WarningCount { get; private set; }
    public string ImportedBy { get; private set; } = "SYSTEM";

    public IReadOnlyCollection<PlanImportRowLog> Rows => _rows.AsReadOnly();

    public static PlanImportBatch Create(
        string fileName,
        string sheetName,
        long strategyMapId,
        int parsedRows,
        int objs,
        int kpis,
        int initiatives,
        int warnings,
        string actorId) =>
        new()
        {
            FileName = fileName.Trim(),
            SheetName = sheetName.Trim(),
            StrategyMapId = strategyMapId,
            ParsedRowCount = parsedRows,
            ImportedObjectivesCount = objs,
            ImportedKpisCount = kpis,
            ImportedInitiativesCount = initiatives,
            WarningCount = warnings,
            ImportedBy = actorId,
            CreatedBy = actorId
        };

    public void AddRowLog(int rowIndex, string perspective, string objective, string kpi, string owner, string status, string? notes) =>
        _rows.Add(new PlanImportRowLog(Id, rowIndex, perspective, objective, kpi, owner, status, notes));
}

public sealed class PlanImportRowLog : Entity<long>
{
    private PlanImportRowLog() { }

    internal PlanImportRowLog(long batchId, int rowNumber, string perspective, string objectiveTitle, string kpiTitle, string ownerName, string importStatus, string? notes)
    {
        PlanImportBatchId = batchId;
        RowNumber = rowNumber;
        PerspectiveLabel = perspective;
        ObjectiveTitle = objectiveTitle;
        KpiTitle = kpiTitle;
        ResponsibleOwner = ownerName;
        ImportStatus = importStatus;
        Notes = notes;
    }

    public long PlanImportBatchId { get; private set; }
    public int RowNumber { get; private set; }
    public string PerspectiveLabel { get; private set; } = string.Empty;
    public string ObjectiveTitle { get; private set; } = string.Empty;
    public string KpiTitle { get; private set; } = string.Empty;
    public string ResponsibleOwner { get; private set; } = string.Empty;
    public string ImportStatus { get; private set; } = "Imported";
    public string? Notes { get; private set; }
}
