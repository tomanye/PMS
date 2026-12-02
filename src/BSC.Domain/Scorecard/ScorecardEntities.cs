using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.Scorecard;

public enum ScorecardWorkflowStatus
{
    Draft = 1,
    PendingEmployeeConsent = 2,
    TargetAccepted = 3,
    TargetRejected = 4,
    PendingSecondLine = 5,
    SecondLineApproved = 6,
    HrResolved = 7,
    Closed = 8
}

public sealed record KpiActualSubmittedDomainEvent(long PerformanceRecordId, long KpiId, long OrgUnitId, long ReportingPeriodId, decimal AchievementPercent) : DomainEventBase;
public sealed record KpiActualApprovedDomainEvent(long PerformanceRecordId, long KpiId, long OrgUnitId, string ReviewerId) : DomainEventBase;

public sealed class ScorecardRoot : AggregateRoot<long>
{
    private ScorecardRoot() { }

    public string Title { get; private set; } = string.Empty;
    public bool IsTemplate { get; private set; }
    public string? TemplateName { get; private set; }
    public long? SourceTemplateId { get; private set; }
    public long? ParentScorecardId { get; private set; }
    public long? StrategyMapId { get; private set; }
    public string? OwnerEmployeeId { get; private set; }
    public long OrgUnitId { get; private set; }
    public string CostCenter { get; private set; } = string.Empty;
    public OrgHierarchyLevel HierarchyLevel { get; private set; }
    public DateOnly FiscalYearFrom { get; private set; }
    public DateOnly FiscalYearTo { get; private set; }
    public SemiAnnualPeriod Period { get; private set; }
    public ScorecardWorkflowStatus WorkflowStatus { get; private set; } = ScorecardWorkflowStatus.Draft;
    public string? EmployeeRejectionReason { get; private set; }
    public string? HrResolutionNote { get; private set; }
    public string? SecondLineApprovedBy { get; private set; }
    public DateTime? SecondLineApprovedAtUtc { get; private set; }

    public static Result<ScorecardRoot> Create(
        string title,
        long orgUnitId,
        string costCenter,
        OrgHierarchyLevel level,
        FiscalYearRange fy,
        SemiAnnualPeriod period,
        long? strategyMapId = null,
        string? ownerRawId = null,
        long? parentScorecardId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            return Result<ScorecardRoot>.Failure("Scorecard title is required.");

        return Result<ScorecardRoot>.Success(new ScorecardRoot
        {
            Title = title.Trim(),
            OrgUnitId = orgUnitId,
            CostCenter = costCenter.Trim().ToUpperInvariant(),
            HierarchyLevel = level,
            FiscalYearFrom = fy.From,
            FiscalYearTo = fy.To,
            Period = period,
            StrategyMapId = strategyMapId,
            OwnerEmployeeId = ownerRawId,
            ParentScorecardId = parentScorecardId
        });
    }

    public Result ApproveSecondLine(string approverEmployeeId)
    {
        if (WorkflowStatus is not (ScorecardWorkflowStatus.TargetAccepted or ScorecardWorkflowStatus.PendingSecondLine))
            return Result.Failure("Scorecard must be accepted before second-line approval.");

        WorkflowStatus = ScorecardWorkflowStatus.SecondLineApproved;
        SecondLineApprovedBy = approverEmployeeId;
        SecondLineApprovedAtUtc = DateTime.UtcNow;
        TouchRevision(approverEmployeeId);
        return Result.Success();
    }
}

public sealed class ReportingPeriod : AggregateRoot<long>
{
    private ReportingPeriod() { }

    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public CycleFrequency Frequency { get; private set; }
    public string FiscalYearLabel { get; private set; } = string.Empty;
    public DateOnly StartDate { get; private set; }
    public DateOnly EndDate { get; private set; }
    public bool IsClosed { get; private set; }

    public static Result<ReportingPeriod> Create(string code, string name, CycleFrequency frequency, string fyLabel, DateOnly start, DateOnly end)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            return Result<ReportingPeriod>.Failure("ReportingPeriod Code and Name are required.");
        if (end < start) return Result<ReportingPeriod>.Failure("ReportingPeriod EndDate cannot be before StartDate.");
        return Result<ReportingPeriod>.Success(new ReportingPeriod
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Frequency = frequency,
            FiscalYearLabel = fyLabel.Trim(),
            StartDate = start,
            EndDate = end
        });
    }

    public Result Update(string name, CycleFrequency frequency, string fyLabel, DateOnly start, DateOnly end, bool isClosed, string actorId)
    {
        if (string.IsNullOrWhiteSpace(name)) return Result.Failure("ReportingPeriod Name is required.");
        if (end < start) return Result.Failure("ReportingPeriod EndDate cannot be before StartDate.");
        Name = name.Trim();
        Frequency = frequency;
        FiscalYearLabel = fyLabel.Trim();
        StartDate = start;
        EndDate = end;
        IsClosed = isClosed;
        TouchRevision(actorId);
        return Result.Success();
    }

    public void Archive(string actorId)
    {
        Status = RecordStatus.Inactive;
        TouchRevision(actorId);
    }
}

public sealed class KpiDefinition : AggregateRoot<long>
{
    private readonly List<KpiPerformanceRecord> _records = [];
    private KpiDefinition() { }

    public string Code { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string? NameAm { get; private set; }
    public string? FormulaDescription { get; private set; }
    public string? FormulaExpression { get; private set; }
    public string? NumeratorLabel { get; private set; }
    public string? DenominatorLabel { get; private set; }
    public long ObjectiveId { get; private set; }
    public long? ScorecardId { get; private set; }
    public long? ParentKpiId { get; private set; }
    public long OrgUnitId { get; private set; }
    public OrgHierarchyLevel HierarchyLevel { get; private set; }
    public string? OwnerEmployeeId { get; private set; }
    public string? ResponsibleOwnerName { get; private set; }
    public string UnitOfMeasure { get; private set; } = "%";
    public KpiMeasurementType MeasurementType { get; private set; } = KpiMeasurementType.Percentage;
    public KpiAggregationMethod AggregationMethod { get; private set; } = KpiAggregationMethod.WeightedAverage;
    public int DecimalPrecision { get; private set; } = 2;
    public decimal? MinAllowableValue { get; private set; }
    public decimal? MaxAllowableValue { get; private set; }
    public KpiPolarity Polarity { get; private set; } = KpiPolarity.HigherIsBetter;
    public InverseCalculationMode InverseCalcMode { get; private set; } = InverseCalculationMode.RatioInverse;
    public CycleFrequency ReportingFrequency { get; private set; } = CycleFrequency.Quarterly;
    public bool InheritRulesFromParent { get; private set; } = true;
    public decimal WeightPercent { get; private set; }
    public decimal BaselineValue { get; private set; }
    public decimal AnnualTargetValue { get; private set; }
    public decimal? RangeMinValue { get; private set; }
    public decimal? RangeMaxValue { get; private set; }
    public int VersionNumber { get; private set; } = 1;

    public IReadOnlyCollection<KpiPerformanceRecord> PerformanceRecords => _records.AsReadOnly();

    public static Result<KpiDefinition> Create(
        string code,
        string name,
        long objectiveId,
        long orgUnitId,
        OrgHierarchyLevel level,
        string unitOfMeasure,
        KpiPolarity polarity,
        InverseCalculationMode inverseMode,
        CycleFrequency frequency,
        decimal weightPercent,
        decimal baselineValue,
        decimal annualTargetValue,
        string? ownerRawId = null,
        long? scorecardId = null,
        long? parentKpiId = null,
        string? formulaDescription = null,
        decimal? rangeMin = null,
        decimal? rangeMax = null)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(name))
            return Result<KpiDefinition>.Failure("KPI code and name are required.");

        if (weightPercent is <= 0 or > 100)
            return Result<KpiDefinition>.Failure("KPI weight must be > 0 and <= 100.");

        if (polarity == KpiPolarity.RangeTarget && (!rangeMin.HasValue || !rangeMax.HasValue || rangeMax < rangeMin))
            return Result<KpiDefinition>.Failure("RangeTarget KPI requires valid RangeMinValue <= RangeMaxValue.");

        return Result<KpiDefinition>.Success(new KpiDefinition
        {
            Code = code.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            FormulaDescription = formulaDescription?.Trim(),
            ObjectiveId = objectiveId,
            ScorecardId = scorecardId,
            ParentKpiId = parentKpiId,
            OrgUnitId = orgUnitId,
            HierarchyLevel = level,
            OwnerEmployeeId = ownerRawId,
            UnitOfMeasure = string.IsNullOrWhiteSpace(unitOfMeasure) ? "%" : unitOfMeasure.Trim(),
            Polarity = polarity,
            InverseCalcMode = inverseMode,
            ReportingFrequency = frequency,
            WeightPercent = weightPercent,
            BaselineValue = baselineValue,
            AnnualTargetValue = annualTargetValue,
            RangeMinValue = rangeMin,
            RangeMaxValue = rangeMax
        });
    }

    public Result Update(
        string name,
        string unitOfMeasure,
        KpiPolarity polarity,
        InverseCalculationMode inverseMode,
        CycleFrequency frequency,
        decimal weightPercent,
        decimal baselineValue,
        decimal annualTargetValue,
        string? ownerRawId,
        string? formulaDescription,
        decimal? rangeMin,
        decimal? rangeMax,
        string actorId)
    {
        if (string.IsNullOrWhiteSpace(name)) return Result.Failure("KPI name is required.");
        if (weightPercent is <= 0 or > 100) return Result.Failure("KPI weight must be > 0 and <= 100.");
        if (polarity == KpiPolarity.RangeTarget && (!rangeMin.HasValue || !rangeMax.HasValue || rangeMax < rangeMin))
            return Result.Failure("RangeTarget KPI requires valid RangeMinValue <= RangeMaxValue.");

        Name = name.Trim();
        UnitOfMeasure = string.IsNullOrWhiteSpace(unitOfMeasure) ? "%" : unitOfMeasure.Trim();
        Polarity = polarity;
        InverseCalcMode = inverseMode;
        ReportingFrequency = frequency;
        WeightPercent = weightPercent;
        BaselineValue = baselineValue;
        AnnualTargetValue = annualTargetValue;
        OwnerEmployeeId = string.IsNullOrWhiteSpace(ownerRawId) ? null : ownerRawId.Trim();
        FormulaDescription = formulaDescription?.Trim();
        RangeMinValue = rangeMin;
        RangeMaxValue = rangeMax;
        TouchRevision(actorId);
        return Result.Success();
    }

    public Result UpdateContext(long objectiveId, long orgUnitId, OrgHierarchyLevel level, string actorId)
    {
        if (objectiveId <= 0 || orgUnitId <= 0)
            return Result.Failure("ObjectiveId and OrgUnitId must be positive.");
        ObjectiveId = objectiveId;
        OrgUnitId = orgUnitId;
        HierarchyLevel = level;
        TouchRevision(actorId);
        return Result.Success();
    }

    public Result<KpiDefinition> CascadeToChild(
        string childCode,
        long childObjectiveId,
        long childOrgUnitId,
        OrgHierarchyLevel childLevel,
        decimal customizedTarget,
        decimal weightPercent,
        string? ownerRawId)
    {
        if (childLevel <= HierarchyLevel)
            return Result<KpiDefinition>.Failure("Cascaded KPI must target a lower organizational hierarchy level.");

        var childRes = Create(
            childCode, Name, childObjectiveId, childOrgUnitId, childLevel,
            UnitOfMeasure, Polarity, InverseCalcMode, ReportingFrequency,
            weightPercent, BaselineValue, customizedTarget, ownerRawId,
            ScorecardId, Id, FormulaDescription, RangeMinValue, RangeMaxValue);

        if (childRes.IsFailure) return childRes;

        var child = childRes.Value!;
        child.ConfigureAdvancedMeasurement(
            NameAm, MeasurementType, AggregationMethod, DecimalPrecision,
            MinAllowableValue, MaxAllowableValue, FormulaExpression,
            NumeratorLabel, DenominatorLabel, ResponsibleOwnerName, true, "SYSTEM");
        return Result<KpiDefinition>.Success(child);
    }

    public Result ConfigureAdvancedMeasurement(
        string? nameAm,
        KpiMeasurementType measurementType,
        KpiAggregationMethod aggregationMethod,
        int decimalPrecision,
        decimal? minAllowableValue,
        decimal? maxAllowableValue,
        string? formulaExpression,
        string? numeratorLabel,
        string? denominatorLabel,
        string? responsibleOwnerName,
        bool inheritRulesFromParent,
        string actorId)
    {
        if (decimalPrecision is < 0 or > 4)
            return Result.Failure("Decimal precision must be between 0 and 4.");

        if (minAllowableValue.HasValue && maxAllowableValue.HasValue && maxAllowableValue < minAllowableValue)
            return Result.Failure("Max allowable value cannot be less than min allowable value.");

        NameAm = nameAm?.Trim();
        MeasurementType = measurementType;
        AggregationMethod = aggregationMethod;
        DecimalPrecision = decimalPrecision;
        MinAllowableValue = minAllowableValue;
        MaxAllowableValue = maxAllowableValue;
        FormulaExpression = formulaExpression?.Trim();
        NumeratorLabel = numeratorLabel?.Trim();
        DenominatorLabel = denominatorLabel?.Trim();
        ResponsibleOwnerName = responsibleOwnerName?.Trim();
        InheritRulesFromParent = inheritRulesFromParent;
        VersionNumber++;
        TouchRevision(actorId);
        return Result.Success();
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

public sealed partial class EvidenceDocument : Entity<long>
{
    private EvidenceDocument() { }
    public long KpiPerformanceRecordId { get; private set; }
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = "application/pdf";
    public string StoragePath { get; private set; } = string.Empty;
    public long FileSizeBytes { get; private set; }
    public string UploadedBy { get; private set; } = string.Empty;

    public static Result<EvidenceDocument> Attach(long recordId, string fileName, string contentType, string storagePath, long sizeBytes, string uploadedBy)
    {
        if (string.IsNullOrWhiteSpace(fileName) || string.IsNullOrWhiteSpace(storagePath))
            return Result<EvidenceDocument>.Failure("Evidence filename and storage path are required.");

        return Result<EvidenceDocument>.Success(new EvidenceDocument
        {
            KpiPerformanceRecordId = recordId,
            FileName = fileName.Trim(),
            ContentType = contentType.Trim(),
            StoragePath = storagePath.Trim(),
            FileSizeBytes = sizeBytes,
            UploadedBy = uploadedBy,
            CreatedBy = uploadedBy
        });
    }
}

public sealed class KpiPerformanceRecord : AggregateRoot<long>
{
    private KpiPerformanceRecord() { }

    public long KpiDefinitionId { get; private set; }
    public long ReportingPeriodId { get; private set; }
    public long OrgUnitId { get; private set; }
    public string? OwnerEmployeeId { get; private set; }
    public decimal BaselineValue { get; private set; }
    public decimal TargetValue { get; private set; }
    public decimal? ActualValue { get; private set; }
    public decimal? NumeratorActual { get; private set; }
    public decimal? DenominatorActual { get; private set; }
    public decimal AchievementPercent { get; private set; }
    public int RatingScore { get; private set; }
    public decimal WeightedScore { get; private set; }
    public KpiPerformanceStatus PerformanceStatus { get; private set; } = KpiPerformanceStatus.NotStarted;
    public PerformanceTier PerformanceTier { get; private set; } = PerformanceTier.Critical;
    public ApprovalStatus ApprovalStatus { get; private set; } = ApprovalStatus.Draft;
    public PerformanceWorkflowStatus WorkflowStage { get; private set; } = PerformanceWorkflowStatus.Draft;
    public string? EvidenceFilePath { get; private set; }
    public string? EvidenceNotes { get; private set; }
    public DateTime? SubmittedAtUtc { get; private set; }
    public string? ReviewedBy { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public string? ReviewerComments { get; private set; }

    public static Result<KpiPerformanceRecord> SubmitActual(
        KpiDefinition kpi,
        long reportingPeriodId,
        decimal targetValue,
        decimal? actualValue,
        string? evidenceFilePath,
        string? evidenceNotes,
        string actorEmployeeId,
        IReadOnlyList<RatingBandRule>? customBands = null)
    {
        var calc = KpiAchievementCalculator.Calculate(
            kpi.Polarity,
            kpi.InverseCalcMode,
            targetValue,
            actualValue,
            kpi.RangeMinValue,
            kpi.RangeMaxValue,
            kpi.WeightPercent,
            customBands);

        var tier = EnterpriseKpiScoringEngine.ClassifyTier(calc.AchievementPercent);
        var record = new KpiPerformanceRecord
        {
            KpiDefinitionId = kpi.Id,
            ReportingPeriodId = reportingPeriodId,
            OrgUnitId = kpi.OrgUnitId,
            OwnerEmployeeId = kpi.OwnerEmployeeId ?? actorEmployeeId,
            BaselineValue = kpi.BaselineValue,
            TargetValue = targetValue,
            ActualValue = actualValue,
            AchievementPercent = calc.AchievementPercent,
            RatingScore = calc.RatingScore,
            WeightedScore = calc.WeightedScore,
            PerformanceStatus = calc.Status,
            PerformanceTier = tier,
            ApprovalStatus = ApprovalStatus.Submitted,
            WorkflowStage = PerformanceWorkflowStatus.Reported,
            EvidenceFilePath = evidenceFilePath?.Trim(),
            EvidenceNotes = evidenceNotes?.Trim(),
            SubmittedAtUtc = DateTime.UtcNow,
            CreatedBy = actorEmployeeId
        };

        record.RaiseDomainEvent(new KpiActualSubmittedDomainEvent(record.Id, kpi.Id, kpi.OrgUnitId, reportingPeriodId, calc.AchievementPercent));
        return Result<KpiPerformanceRecord>.Success(record);
    }

    public void SetNumeratorDenominator(decimal? numerator, decimal? denominator, PerformanceWorkflowStatus stage)
    {
        NumeratorActual = numerator;
        DenominatorActual = denominator;
        WorkflowStage = stage;
    }

    public Result UpdateActual(
        KpiDefinition kpi,
        decimal targetValue,
        decimal? actualValue,
        string? evidenceFilePath,
        string? evidenceNotes,
        string actorEmployeeId,
        IReadOnlyList<RatingBandRule>? customBands = null)
    {
        if (ApprovalStatus == ApprovalStatus.Approved)
            return Result.Failure("Approved KPI records are locked and cannot be edited.");

        var calc = KpiAchievementCalculator.Calculate(
            kpi.Polarity,
            kpi.InverseCalcMode,
            targetValue,
            actualValue,
            kpi.RangeMinValue,
            kpi.RangeMaxValue,
            kpi.WeightPercent,
            customBands);

        TargetValue = targetValue;
        ActualValue = actualValue;
        AchievementPercent = calc.AchievementPercent;
        RatingScore = calc.RatingScore;
        WeightedScore = calc.WeightedScore;
        PerformanceStatus = calc.Status;
        PerformanceTier = EnterpriseKpiScoringEngine.ClassifyTier(calc.AchievementPercent);
        EvidenceFilePath = evidenceFilePath?.Trim();
        EvidenceNotes = evidenceNotes?.Trim();
        if (ApprovalStatus == ApprovalStatus.Rejected)
            ApprovalStatus = ApprovalStatus.Submitted;
        SubmittedAtUtc = DateTime.UtcNow;
        TouchRevision(actorEmployeeId);
        return Result.Success();
    }

    public Result Approve(string reviewerEmployeeId, string? comments)
    {
        if (ApprovalStatus == ApprovalStatus.Approved)
            return Result.Failure("Approved KPI records are locked and cannot be re-approved.");

        ApprovalStatus = ApprovalStatus.Approved;
        ReviewedBy = reviewerEmployeeId;
        ReviewedAtUtc = DateTime.UtcNow;
        ReviewerComments = comments?.Trim();
        TouchRevision(reviewerEmployeeId);
        RaiseDomainEvent(new KpiActualApprovedDomainEvent(Id, KpiDefinitionId, OrgUnitId, reviewerEmployeeId));
        return Result.Success();
    }

    public Result Reject(string reviewerEmployeeId, string comments)
    {
        if (ApprovalStatus == ApprovalStatus.Approved)
            return Result.Failure("Approved KPI records are immutable unless reverted by Corporate HR.");

        if (string.IsNullOrWhiteSpace(comments))
            return Result.Failure("Rejection requires reviewer comments.");

        ApprovalStatus = ApprovalStatus.Rejected;
        ReviewedBy = reviewerEmployeeId;
        ReviewedAtUtc = DateTime.UtcNow;
        ReviewerComments = comments.Trim();
        TouchRevision(reviewerEmployeeId);
        return Result.Success();
    }
}
