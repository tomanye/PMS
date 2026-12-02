namespace BSC.Shared;

public interface IDomainEvent
{
    Guid EventId { get; }
    DateTime OccurredOnUtc { get; }
}

public abstract record DomainEventBase : IDomainEvent
{
    public Guid EventId { get; } = Guid.NewGuid();
    public DateTime OccurredOnUtc { get; } = DateTime.UtcNow;
}

public enum RecordStatus
{
    Active = 1,
    Inactive = 2,
    Deleted = 3
}

/// <summary>
/// Configurable 8-level organizational cascading hierarchy preserved from OnePMS:
/// CEO -> DeputyCEO -> Executive -> Directorate -> Department -> Team -> Branch -> Individual
/// </summary>
public enum OrgHierarchyLevel
{
    CEO = 1,
    DeputyCEO = 2,
    Executive = 3,
    Directorate = 4,
    Department = 5,
    Team = 6,
    Branch = 7,
    Individual = 8
}

public enum PerspectiveKind
{
    Financial = 1,
    Customer = 2,
    InternalProcess = 3,
    LearningAndGrowth = 4
}

public enum KpiPolarity
{
    HigherIsBetter = 1,
    LowerIsBetter = 2,
    RangeTarget = 3
}

public enum InverseCalculationMode
{
    Br033LinearInverse = 1, // ((2 * Target - Actual) / |Target|) * 100
    RatioInverse = 2        // (Target / Actual) * 100
}

public enum CycleFrequency
{
    Monthly = 1,
    Quarterly = 2,
    SemiAnnual = 3,
    Annual = 4,
    Custom = 5
}

public enum SemiAnnualPeriod
{
    First = 1,
    Second = 2
}

public enum KpiPerformanceStatus
{
    NotStarted = 1,
    OnTrack = 2,
    AtRisk = 3,
    OffTrack = 4,
    Exceeded = 5
}

public enum ApprovalStatus
{
    Draft = 1,
    Submitted = 2,
    Approved = 3,
    Rejected = 4
}

public sealed record Result(bool IsSuccess, string? Error)
{
    public bool IsFailure => !IsSuccess;
    public static Result Success() => new(true, null);
    public static Result Failure(string error) => new(false, error);
}

public sealed record Result<T>(bool IsSuccess, T? Value, string? Error)
{
    public bool IsFailure => !IsSuccess;
    public static Result<T> Success(T value) => new(true, value, null);
    public static Result<T> Failure(string error) => new(false, default, error);
}

/// <summary>
/// BR-001: 8-digit zero-padded EmployeeId normalization across the enterprise.
/// </summary>
public readonly record struct EmployeeId
{
    public string Value { get; }
    private EmployeeId(string value) => Value = value;

    public static Result<EmployeeId> Create(string? rawId)
    {
        if (string.IsNullOrWhiteSpace(rawId))
            return Result<EmployeeId>.Failure("Employee ID cannot be empty.");

        var trimmed = rawId.Trim();
        if (trimmed.Length > 8)
            return Result<EmployeeId>.Failure($"Employee ID '{trimmed}' exceeds 8 characters.");

        return Result<EmployeeId>.Success(new EmployeeId(trimmed.PadLeft(8, '0')));
    }

    public override string ToString() => Value;
}

/// <summary>
/// BR-017: Fiscal Year runs July 1 to June 30.
/// </summary>
public readonly record struct FiscalYearRange(DateOnly From, DateOnly To)
{
    public string Label => $"FY {From.Year}/{To.Year % 100:D2}";

    public static FiscalYearRange FromDate(DateOnly date)
    {
        var startYear = date.Month >= 7 ? date.Year : date.Year - 1;
        return new FiscalYearRange(
            new DateOnly(startYear, 7, 1),
            new DateOnly(startYear + 1, 6, 30));
    }
}

public static class PmsRoles
{
    public const string SuperAdmin = "SuperAdmin";
    public const string CorporateHr = "Corporate_HR";
    public const string CorporateVp = "Corporate_VP";
    public const string Director = "Director";
    public const string Manager = "Manager";
    public const string BranchManager = "Branch_Manager";
    public const string TeamLeader = "Team_Leader";
    public const string DivisionalHrMgmt = "Divisional_HR_Mgmt";
    public const string DivisionalHrNonMgmt = "Divisional_HR_NonMgmt";
    public const string NonManagementEmployee = "Non_ManagementEmployee";

    public const string ExecutivesAndAdmin = $"{SuperAdmin},{CorporateHr},{CorporateVp},{Director}";
    public const string SupervisorsAndHr = $"{SuperAdmin},{CorporateHr},{CorporateVp},{Director},{Manager},{BranchManager},{TeamLeader},{DivisionalHrMgmt},{DivisionalHrNonMgmt}";
    public const string HrOnly = $"{SuperAdmin},{CorporateHr},{DivisionalHrMgmt},{DivisionalHrNonMgmt}";
}

public enum CascadeApprovalStatus
{
    PendingApproval = 1,
    Approved = 2,
    Rejected = 3
}

public enum ActionPlanStatus
{
    NotStarted = 1,
    InProgress = 2,
    Completed = 3,
    Blocked = 4
}

public enum ReportType
{
    ExecutiveBalancedScorecard = 1,
    FourPerspectivePerformance = 2,
    StrategicObjective = 3,
    KpiActualVsTarget = 4,
    OrganizationalPerformance = 5,
    BranchAndDepartmentComparison = 6,
    IndividualEmployeePerformance = 7,
    CascadingAlignment = 8,
    StrategicInitiative = 9,
    RiskAndCorrectiveAction = 10,
    CycleComparison = 11,
    HistoricalComparison = 12,
    ApprovalAndGovernance = 13
}

public enum ExportFormat
{
    HtmlPrintable = 1,
    Csv = 2,
    Excel = 3,
    Pdf = 4
}

public sealed record ListQueryRequest(
    string? Search = null,
    string? SortBy = null,
    bool SortDescending = false,
    int Page = 1,
    int PageSize = 20,
    bool IncludeArchived = false)
{
    public int NormalizedPage => Page < 1 ? 1 : Page;
    public int NormalizedPageSize => PageSize is < 1 or > 200 ? 20 : PageSize;
}

public sealed record PagedResult<T>(
    IReadOnlyList<T> Items,
    int TotalCount,
    int Page,
    int PageSize)
{
    public int TotalPages => PageSize <= 0 ? 1 : (int)Math.Ceiling((double)TotalCount / PageSize);
}

public enum KpiMeasurementType
{
    Percentage = 1,
    NumberCount = 2,
    CurrencyEtb = 3,
    AverageMean = 4,
    RatioRate = 5,
    IndexScore = 6,
    BinaryYesNo = 7,
    DurationTime = 8,
    QuantityVolume = 9
}

public enum KpiAggregationMethod
{
    Sum = 1,
    Average = 2,
    WeightedAverage = 3,
    NumeratorDenominator = 4
}

public enum PerformanceTier
{
    Critical = 1,          // < 50%
    NeedsImprovement = 2,  // 50% - 74.99%
    Satisfactory = 3,      // 75% - 89.99%
    Good = 4,              // 90% - 99.99%
    Excellent = 5          // >= 100%
}

public enum PlanWorkflowStatus
{
    Preparation = 1,
    InReview = 2,
    Approved = 3,
    Published = 4,
    Archived = 5
}

public enum PerformanceWorkflowStatus
{
    Draft = 1,
    Reported = 2,
    Validated = 3,
    Evaluated = 4,
    Returned = 5
}

public enum BscLanguage
{
    Amharic = 1,
    English = 2
}

/// <summary>
/// Full 13-month Ethiopian calendar sequence starting from Meskerem (መስከረም)
/// through Nehase (ነሐሴ), with Pagume (ጳጉሜ) as the separate 13th month.
/// </summary>
public enum EthiopianMonth
{
    Meskerem = 1,  // መስከረም
    Tikimt = 2,    // ጥቅምት
    Hidar = 3,     // ኅዳር
    Tahsas = 4,    // ታኅሣሥ
    Tir = 5,       // ጥር
    Yekatit = 6,   // የካቲት
    Megabit = 7,   // መጋቢት
    Miyazya = 8,   // ሚያዝያ
    Ginbot = 9,    // ግንቦት
    Sene = 10,     // ሰኔ
    Hamle = 11,    // ሐምሌ
    Nehase = 12,   // ነሐሴ
    Pagume = 13    // ጳጉሜ
}

public enum CalendarDisplayMode
{
    EthiopianPrimary = 1,
    DualEthiopianGregorian = 2,
    GregorianPrimary = 3
}

public enum StrategicPriority
{
    Low = 1,
    Medium = 2,
    High = 3,
    Critical = 4
}

public static class OrgUnitTypes
{
    public const string Organization = "Organization";
    public const string Directorate = "Directorate";
    public const string Department = "Department";
    public const string Section = "Section";
    public const string Team = "Team";
    public const string Unit = "Unit";
    public const string Branch = "Branch";
    public const string Individual = "Individual";

    public static readonly IReadOnlyList<string> All =
    [
        Organization,
        Directorate,
        Department,
        Section,
        Team,
        Unit,
        Branch,
        Individual
    ];

    public static string FromLevel(OrgHierarchyLevel level) => level switch
    {
        OrgHierarchyLevel.CEO or OrgHierarchyLevel.DeputyCEO or OrgHierarchyLevel.Executive => Organization,
        OrgHierarchyLevel.Directorate => Directorate,
        OrgHierarchyLevel.Department => Department,
        OrgHierarchyLevel.Team => Team,
        OrgHierarchyLevel.Branch => Branch,
        OrgHierarchyLevel.Individual => Individual,
        _ => Unit
    };
}
