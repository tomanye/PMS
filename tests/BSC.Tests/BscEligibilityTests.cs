using AutoMapper;
using BSC.Application.Abstractions;
using BSC.Application.Analytics;
using BSC.Application.Eligibility;
using BSC.Application.Evaluation;
using BSC.Domain.Analytics;
using BSC.Domain.Common;
using BSC.Domain.Evaluation;
using BSC.Domain.Organization;
using BSC.Domain.Scorecard;
using BSC.Shared;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace BSC.Tests;

public sealed class BscEligibilityDomainTests
{
    private static ReportingPeriod MakeQ1Period() =>
        ReportingPeriod.Create(
            "FY26-Q1", "FY 2026/27 Q1", CycleFrequency.Quarterly,
            "FY 2026/27", new DateOnly(2026, 7, 1), new DateOnly(2026, 9, 30)).Value!;

    [Fact]
    public void Evaluate_FullPeriodActiveEmployee_ReturnsEligibleWithFullWeight()
    {
        var period = MakeQ1Period(); // 92 days (Jul 1 - Sep 30)
        var emp = Employee.Create("1001", "Selam Bekele", "selam@bsc.local", "Director", 1, "CORP01", null,
            hireDate: new DateOnly(2022, 1, 10)).Value!;

        var outcome = BscEligibilityPolicy.Evaluate(emp, period);

        outcome.Status.Should().Be(BscEligibilityStatus.Eligible);
        outcome.Reason.Should().Be(BscExclusionReason.None);
        outcome.ActiveDaysInPeriod.Should().Be(92);
        outcome.TotalPeriodDays.Should().Be(92);
        outcome.ProratedWeightFactor.Should().Be(1.0000m);
    }

    [Fact]
    public void Evaluate_MidPeriodJoinerAboveMinimumThreshold_ReturnsPartiallyEligibleWithExactProration()
    {
        var period = MakeQ1Period(); // 92 days
        var emp = Employee.Create("1002", "Hanna Girma", "hanna@bsc.local", "Analyst", 1, "RET210", "1",
            hireDate: new DateOnly(2026, 8, 16)).Value!; // Aug 16..Sep 30 = 46 active days

        var outcome = BscEligibilityPolicy.Evaluate(emp, period, minimumActiveDaysThreshold: 30);

        outcome.Status.Should().Be(BscEligibilityStatus.PartiallyEligible);
        outcome.Reason.Should().Be(BscExclusionReason.NewHireProbation);
        outcome.ActiveDaysInPeriod.Should().Be(46);
        outcome.TotalPeriodDays.Should().Be(92);
        outcome.ProratedWeightFactor.Should().Be(0.5000m);
    }

    [Fact]
    public void Evaluate_LateJoinerBelowMinimumThreshold_ReturnsNonEligibleProbation()
    {
        var period = MakeQ1Period();
        var emp = Employee.Create("1003", "Robel Tadesse", "robel@bsc.local", "Trainee", 1, "RET210", "1",
            hireDate: new DateOnly(2026, 9, 15)).Value!; // 16 active days < 30

        var outcome = BscEligibilityPolicy.Evaluate(emp, period, minimumActiveDaysThreshold: 30);

        outcome.Status.Should().Be(BscEligibilityStatus.NonEligible);
        outcome.Reason.Should().Be(BscExclusionReason.NewHireProbation);
        outcome.ActiveDaysInPeriod.Should().Be(0);
        outcome.ProratedWeightFactor.Should().Be(0.0000m);
    }

    [Fact]
    public void Evaluate_MaternityAndSickLeaveOverlap_ComputesExcludedDaysAccurately()
    {
        var period = MakeQ1Period(); // Jul 1..Sep 30 (92 days)

        var matEmp = Employee.Create("1004", "Meron Alemu", "meron@bsc.local", "Officer", 1, "RET210", "1",
            hireDate: new DateOnly(2021, 5, 1),
            lifecycleStatus: EmployeeLifecycleStatus.MaternityLeave,
            leaveStartDate: new DateOnly(2026, 7, 1),
            leaveEndDate: new DateOnly(2026, 10, 15)).Value!;

        var matOutcome = BscEligibilityPolicy.Evaluate(matEmp, period);
        matOutcome.Status.Should().Be(BscEligibilityStatus.NonEligible);
        matOutcome.Reason.Should().Be(BscExclusionReason.MaternityLeave);

        // Partial sick leave (Jul 1..Jul 31 = 31 excluded days, 61 active days left)
        var partialSick = Employee.Create("1005", "Dawit Tesfaye", "dawit@bsc.local", "Lead", 1, "FIN110", "1",
            hireDate: new DateOnly(2020, 4, 1),
            lifecycleStatus: EmployeeLifecycleStatus.SickLeave,
            leaveStartDate: new DateOnly(2026, 7, 1),
            leaveEndDate: new DateOnly(2026, 7, 31)).Value!;

        var sickOutcome = BscEligibilityPolicy.Evaluate(partialSick, period, minimumActiveDaysThreshold: 30);
        sickOutcome.Status.Should().Be(BscEligibilityStatus.PartiallyEligible);
        sickOutcome.Reason.Should().Be(BscExclusionReason.SickLeave);
        sickOutcome.ActiveDaysInPeriod.Should().Be(61);
        sickOutcome.ProratedWeightFactor.Should().Be(Math.Round(61m / 92m, 4));
    }

    [Fact]
    public void Evaluate_SeparatedBeforeCutoff_ReturnsNonEligibleSeparated()
    {
        var period = MakeQ1Period();
        var sepEmp = Employee.Create("1006", "Abebe Kebede", "abebe@bsc.local", "RM", 1, "RET200", "1",
            hireDate: new DateOnly(2019, 1, 1),
            lifecycleStatus: EmployeeLifecycleStatus.Separated,
            separationDate: new DateOnly(2026, 7, 10)).Value!; // 10 days < 30 threshold

        var outcome = BscEligibilityPolicy.Evaluate(sepEmp, period, minimumActiveDaysThreshold: 30);

        outcome.Status.Should().Be(BscEligibilityStatus.NonEligible);
        outcome.Reason.Should().Be(BscExclusionReason.Separated);
        outcome.ActiveDaysInPeriod.Should().Be(0);
    }

    [Fact]
    public void EmployeeBscEligibility_EnforcesInvariantsAndScoreLockTransition()
    {
        var invalidDates = EmployeeBscEligibility.Create(
            "1001", 1, 1, "CORP01", BscEligibilityStatus.Eligible, BscExclusionReason.None,
            new DateOnly(2026, 9, 30), new DateOnly(2026, 7, 1), 92, 92, "Invalid dates", "1", false);
        invalidDates.IsFailure.Should().BeTrue();

        var missingJustification = EmployeeBscEligibility.Create(
            "1001", 1, 1, "CORP01", BscEligibilityStatus.NonEligible, BscExclusionReason.ExtendedLeave,
            new DateOnly(2026, 7, 1), new DateOnly(2026, 9, 30), 0, 92, "  ", "1", false);
        missingJustification.IsFailure.Should().BeTrue();

        var nonEligible = EmployeeBscEligibility.Create(
            "1001", 1, 1, "CORP01", BscEligibilityStatus.NonEligible, BscExclusionReason.MaternityLeave,
            new DateOnly(2026, 7, 1), new DateOnly(2026, 9, 30), 0, 92, "Approved maternity leave", "1", true).Value!;

        nonEligible.IsScoreLocked.Should().BeTrue();
        nonEligible.EnsureEditableForScoring().IsFailure.Should().BeTrue();

        var overrideRes = nonEligible.OverrideEligibility(
            BscEligibilityStatus.PartiallyEligible, BscExclusionReason.MaternityLeave,
            new DateOnly(2026, 8, 16), new DateOnly(2026, 9, 30), 46, 92,
            "Returned early from leave per HR memo #HR-412.", "00000001");

        overrideRes.IsSuccess.Should().BeTrue();
        nonEligible.IsScoreLocked.Should().BeFalse();
        nonEligible.IsSystemDerived.Should().BeFalse();
        nonEligible.ProratedWeightFactor.Should().Be(0.5000m);
        nonEligible.ProrateTarget(100m).Should().Be(50.00m);
        nonEligible.ProrateWeightedScore(100m, 20m).Should().Be(10.00m);
        nonEligible.EnsureEditableForScoring().IsSuccess.Should().BeTrue();

        var missingEligibleJustification = EmployeeBscEligibility.Create(
            "1001", 1, 1, "CORP01", BscEligibilityStatus.Eligible, BscExclusionReason.None,
            new DateOnly(2026, 7, 1), new DateOnly(2026, 9, 30), 92, 92, "", "1", true);
        missingEligibleJustification.IsFailure.Should().BeTrue();

        var invalidPartialDays = EmployeeBscEligibility.Create(
            "1001", 1, 1, "CORP01", BscEligibilityStatus.PartiallyEligible, BscExclusionReason.SickLeave,
            new DateOnly(2026, 7, 1), new DateOnly(2026, 9, 30), 0, 92, "Partial sick leave", "1", false);
        invalidPartialDays.IsFailure.Should().BeTrue();
    }
}

public sealed class BscEligibilityApplicationAndRollupTests
{
    private static void SetId<T>(T entity, long id) where T : Entity<long> =>
        typeof(Entity<long>).GetProperty(nameof(Entity<long>.Id))!.SetValue(entity, id);

    private sealed class FakeCurrentUser : ICurrentUserContext
    {
        public bool IsAuthenticated => true;
        public EmployeeId EmployeeId => EmployeeId.Create("00000001").Value;
        public long? OrgUnitId => 1;
        public string CostCenterPrefix3 => "ALL";
        public string FullName => "Test Approver";
        public string Email => "approver@bsc.local";
        public IReadOnlyList<string> Roles => [PmsRoles.CorporateHr];
        public IReadOnlyList<string> Permissions => [];
        public string DashboardPersona => "Manager";
        public bool HasUnrestrictedEnterpriseScope => true;
        public bool IsInRole(string role) => role == PmsRoles.CorporateHr;
        public bool HasPermission(string permission) => false;
        public bool HasAnyPermission(params string[] permissions) => false;
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken ct = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }
    }

    private sealed class InMemoryEligibilityRepo : IBscEligibilityRepository
    {
        private long _nextId = 1;
        public List<EmployeeBscEligibility> Items { get; } = [];

        public Task<EmployeeBscEligibility?> FindAsync(long id, CancellationToken ct = default) =>
            Task.FromResult(Items.FirstOrDefault(x => x.Id == id));

        public Task<EmployeeBscEligibility?> FindByEmployeeAndPeriodAsync(string employeeId, long evaluationPeriodId, CancellationToken ct = default) =>
            Task.FromResult(Items.FirstOrDefault(x => x.EmployeeId == employeeId && x.EvaluationPeriodId == evaluationPeriodId));

        public Task<IReadOnlyList<EmployeeBscEligibility>> ListByPeriodAsync(long evaluationPeriodId, long? orgUnitId = null, BscEligibilityStatus? status = null, BscExclusionReason? reason = null, CancellationToken ct = default)
        {
            IEnumerable<EmployeeBscEligibility> q = Items.Where(x => x.EvaluationPeriodId == evaluationPeriodId);
            if (orgUnitId.HasValue) q = q.Where(x => x.OrgUnitId == orgUnitId.Value);
            if (status.HasValue) q = q.Where(x => x.EligibilityStatus == status.Value);
            if (reason.HasValue) q = q.Where(x => x.ExclusionReason == reason.Value);
            return Task.FromResult<IReadOnlyList<EmployeeBscEligibility>>(q.ToList());
        }

        public Task<IReadOnlyList<EmployeeBscEligibility>> ListAllActiveAsync(CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<EmployeeBscEligibility>>(Items.ToList());

        public Task<HashSet<string>> GetNonEligibleEmployeeIdsAsync(long evaluationPeriodId, CancellationToken ct = default) =>
            Task.FromResult(Items
                .Where(x => x.EvaluationPeriodId == evaluationPeriodId && x.EligibilityStatus == BscEligibilityStatus.NonEligible)
                .Select(x => x.EmployeeId)
                .ToHashSet(StringComparer.OrdinalIgnoreCase));

        public Task AddAsync(EmployeeBscEligibility eligibility, CancellationToken ct = default)
        {
            SetId(eligibility, _nextId++);
            Items.Add(eligibility);
            return Task.CompletedTask;
        }

        public async Task AddRangeAsync(IEnumerable<EmployeeBscEligibility> eligibilities, CancellationToken ct = default)
        {
            foreach (var item in eligibilities) await AddAsync(item, ct);
        }
    }

    private sealed class StubReadRepo : IBscReadRepository
    {
        public List<OrgUnit> OrgUnits { get; } = [];
        public List<Employee> Employees { get; } = [];
        public List<ReportingPeriod> Periods { get; } = [];
        public List<PerformanceEvaluation> Evaluations { get; } = [];
        public List<StrategicObjective> Objectives { get; } = [];
        public List<KpiDefinition> Kpis { get; } = [];
        public List<KpiPerformanceRecord> Records { get; } = [];

        public Task<IReadOnlyList<OrgUnit>> GetOrgUnitsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<OrgUnit>>(OrgUnits);
        public Task<IReadOnlyList<Employee>> GetEmployeesAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<Employee>>(Employees);
        public Task<IReadOnlyList<StrategicObjective>> GetObjectivesAsync(long? orgUnitId, PerspectiveKind? perspective, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<StrategicObjective>>(Objectives);
        public Task<IReadOnlyList<ObjectiveCascadeLink>> GetCascadeLinksAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ObjectiveCascadeLink>>([]);
        public Task<IReadOnlyList<KpiDefinition>> GetKpisAsync(long? orgUnitId, long? objectiveId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<KpiDefinition>>(Kpis);
        public Task<IReadOnlyList<KpiPerformanceRecord>> GetKpiRecordsAsync(long? kpiId, long? reportingPeriodId, long? orgUnitId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<KpiPerformanceRecord>>(Records);
        public Task<IReadOnlyList<ReportingPeriod>> GetReportingPeriodsAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ReportingPeriod>>(Periods);
        public Task<IReadOnlyList<KpiInitiative>> GetInitiativesAsync(long? objectiveId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<KpiInitiative>>([]);
        public Task<IReadOnlyList<PerformanceEvaluation>> GetEvaluationsAsync(string? employeeId, long? reportingPeriodId, CancellationToken ct = default) =>
            Task.FromResult<IReadOnlyList<PerformanceEvaluation>>(
                Evaluations.Where(e => (!reportingPeriodId.HasValue || e.ReportingPeriodId == reportingPeriodId.Value) &&
                                       (string.IsNullOrWhiteSpace(employeeId) || e.EmployeeId == employeeId)).ToList());
        public Task<IReadOnlyList<ActingDelegationWindow>> GetActiveDelegationsAsync(string employeeId, DateTime utcNow, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ActingDelegationWindow>>([]);
    }

    private sealed class InMemoryEvaluationRepo : IEvaluationRepository
    {
        public List<PerformanceEvaluation> Items { get; } = [];
        public Task<PerformanceEvaluation?> FindAsync(long evaluationId, CancellationToken ct = default) =>
            Task.FromResult(Items.FirstOrDefault(x => x.Id == evaluationId));
        public Task AddAsync(PerformanceEvaluation eval, CancellationToken ct = default)
        {
            SetId(eval, Items.Count + 1);
            Items.Add(eval);
            return Task.CompletedTask;
        }
    }

    private sealed class StubReportingRepo : IEnterpriseReportingRepository
    {
        public Task<IReadOnlyList<ReportTemplate>> ListTemplatesAsync(string ownerEmployeeId, CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ReportTemplate>>([]);
        public Task<ReportTemplate?> FindTemplateAsync(long id, CancellationToken ct = default) => Task.FromResult<ReportTemplate?>(null);
        public Task AddTemplateAsync(ReportTemplate template, CancellationToken ct = default) => Task.CompletedTask;
        public Task<IReadOnlyList<ScheduledReportSubscription>> ListSchedulesAsync(CancellationToken ct = default) => Task.FromResult<IReadOnlyList<ScheduledReportSubscription>>([]);
        public Task AddScheduleAsync(ScheduledReportSubscription sub, CancellationToken ct = default) => Task.CompletedTask;
    }

    [Fact]
    public void AutoMapperProfile_ConfigurationIsValid()
    {
        var cfg = new MapperConfiguration(
            c => c.AddProfile<BscEligibilityMappingProfile>(),
            NullLoggerFactory.Instance);
        cfg.AssertConfigurationIsValid();
    }

    [Fact]
    public void FluentValidation_EnforcesDateRangeReasonAndJustification()
    {
        var validator = new SetEmployeeBscEligibilityValidator();

        var bad = validator.Validate(new SetEmployeeBscEligibilityCommand(
            "00001001", 1, BscEligibilityStatus.NonEligible, BscExclusionReason.None,
            new DateOnly(2026, 9, 1), new DateOnly(2026, 7, 1), 0, ""));

        bad.IsValid.Should().BeFalse();
        bad.Errors.Should().Contain(e => e.PropertyName == nameof(SetEmployeeBscEligibilityCommand.EffectiveTo));
        bad.Errors.Should().Contain(e => e.PropertyName == nameof(SetEmployeeBscEligibilityCommand.ExclusionReason));
        bad.Errors.Should().Contain(e => e.PropertyName == nameof(SetEmployeeBscEligibilityCommand.Justification));

        var good = validator.Validate(new SetEmployeeBscEligibilityCommand(
            "00001001", 1, BscEligibilityStatus.NonEligible, BscExclusionReason.SickLeave,
            new DateOnly(2026, 7, 1), new DateOnly(2026, 9, 30), 0, "Certified extended sick leave."));
        good.IsValid.Should().BeTrue();
    }

    [Fact]
    public async Task NonEligibleEmployee_IsBlockedFromScoring_AndExcludedFromRollupsUnlessAuditModeEnabled()
    {
        var unit = OrgUnit.Create("FIN-DEPT", "Finance Department", OrgHierarchyLevel.Department, null, "FIN100", "00000001", "HQ", false).Value!;
        SetId(unit, 1);

        var period = ReportingPeriod.Create("FY26-Q1", "FY26 Q1", CycleFrequency.Quarterly, "FY 2026/27", new DateOnly(2026, 7, 1), new DateOnly(2026, 9, 30)).Value!;
        SetId(period, 1);

        var activeEmp = Employee.Create("00000001", "Active User", "a@bsc.local", "Director", 1, "FIN100", null, hireDate: new DateOnly(2020, 1, 1)).Value!;
        var leaveEmp = Employee.Create("00000002", "Leave User", "b@bsc.local", "Analyst", 1, "FIN100", "00000001",
            hireDate: new DateOnly(2020, 1, 1), lifecycleStatus: EmployeeLifecycleStatus.MaternityLeave,
            leaveStartDate: new DateOnly(2026, 7, 1), leaveEndDate: new DateOnly(2026, 9, 30)).Value!;

        var readRepo = new StubReadRepo();
        readRepo.OrgUnits.Add(unit);
        readRepo.Periods.Add(period);
        readRepo.Employees.AddRange([activeEmp, leaveEmp]);

        var eligRepo = new InMemoryEligibilityRepo();
        var uow = new FakeUnitOfWork();
        var user = new FakeCurrentUser();
        var evalRepo = new InMemoryEvaluationRepo();

        // 1. Evaluate Period Eligibility via CQRS handler
        var cmdHandler = new BscEligibilityCommandHandlers(eligRepo, readRepo, uow, user);
        var evalCount = await cmdHandler.Handle(new EvaluatePeriodEligibilityCommand(1), CancellationToken.None);
        evalCount.IsSuccess.Should().BeTrue();
        evalCount.Value.Should().Be(2);

        // 2. Verify scoring submission blocks Non-Eligible employee
        var evaluateHandler = new EvaluateEmployeeKpisHandler(evalRepo, eligRepo, uow);
        var blockedRes = await evaluateHandler.Handle(new EvaluateEmployeeKpisCommand("00000002", 1, "FIN100", 1, 40m, 2.0m), CancellationToken.None);
        blockedRes.IsFailure.Should().BeTrue();
        blockedRes.Error.Should().Contain("Non-Eligible");

        // 3. Simulate active evaluation (4.45) + legacy evaluation on excluded employee (1.50) to prove rollup exclusion
        var evalActive = PerformanceEvaluation.Create("00000001", 1, 1, 110m, 4.5m, 1.0000m).Value!;
        var evalExcluded = PerformanceEvaluation.Create("00000002", 1, 1, 30m, 1.5m, 0.0000m).Value!;
        readRepo.Evaluations.AddRange([evalActive, evalExcluded]);

        var dashHandler = new Get207010DashboardHandler(readRepo, eligRepo, user);
        var cleanSnapshot = await dashHandler.Handle(new Get207010DashboardQuery(ReportingPeriodId: 1, IncludeNonEligibleAudit: false), CancellationToken.None);
        cleanSnapshot.Distribution207010.TotalEvaluated.Should().Be(1);
        cleanSnapshot.Distribution207010.EnterpriseAverageScoreOutOf5.Should().Be(evalActive.FinalScoreOutOf5);

        var auditSnapshot = await dashHandler.Handle(new Get207010DashboardQuery(ReportingPeriodId: 1, IncludeNonEligibleAudit: true), CancellationToken.None);
        auditSnapshot.Distribution207010.TotalEvaluated.Should().Be(2);

        // 4. Verify Summary Query breakdown counts
        var mapper = new MapperConfiguration(
            c => c.AddProfile<BscEligibilityMappingProfile>(),
            NullLoggerFactory.Instance).CreateMapper();
        var queryHandler = new BscEligibilityQueryHandlers(eligRepo, readRepo, mapper, user);
        var summary = await queryHandler.Handle(new GetPeriodEligibilitySummaryQuery(1), CancellationToken.None);
        summary.TotalEvaluatedEmployees.Should().Be(2);
        summary.EligibleCount.Should().Be(1);
        summary.NonEligibleCount.Should().Be(1);
        summary.ByReason.Single(r => r.Reason == BscExclusionReason.MaternityLeave).Count.Should().Be(1);

        // 5. Verify Enterprise Reporting excludes NonEligible KPI owners unless audit flag is enabled
        var obj = StrategicObjective.Create(1, null, "FIN-1", "Grow Net Income", PerspectiveKind.Financial, 1, OrgHierarchyLevel.Department, 100m).Value!;
        SetId(obj, 10);
        readRepo.Objectives.Add(obj);

        var kpi1 = KpiDefinition.Create("KPI-ACT", "Active KPI", 10, 1, OrgHierarchyLevel.Department, "%", KpiPolarity.HigherIsBetter, InverseCalculationMode.Br033LinearInverse, CycleFrequency.Quarterly, 50m, 80m, 100m, "00000001").Value!;
        SetId(kpi1, 101);
        var kpi2 = KpiDefinition.Create("KPI-EXC", "Excluded Emp KPI", 10, 1, OrgHierarchyLevel.Individual, "%", KpiPolarity.HigherIsBetter, InverseCalculationMode.Br033LinearInverse, CycleFrequency.Quarterly, 50m, 80m, 100m, "00000002").Value!;
        SetId(kpi2, 102);
        readRepo.Kpis.AddRange([kpi1, kpi2]);

        var rec1 = KpiPerformanceRecord.SubmitActual(kpi1, 1, 100m, 100m, null, null, "00000001").Value!;
        var rec2 = KpiPerformanceRecord.SubmitActual(kpi2, 1, 100m, 20m, null, null, "00000002").Value!;
        readRepo.Records.AddRange([rec1, rec2]);

        var rptHandler = new EnterpriseReportingHandlers(readRepo, new StubReportingRepo(), eligRepo, uow, user);
        var standardReport = await rptHandler.Handle(new BuildReportQuery(ReportType.KpiActualVsTarget, ReportingPeriodId: 1, IncludeNonEligibleAudit: false), CancellationToken.None);
        standardReport.Rows.Should().HaveCount(1);
        standardReport.SummaryAveragePercent.Should().Be(100.00m);

        var auditReport = await rptHandler.Handle(new BuildReportQuery(ReportType.KpiActualVsTarget, ReportingPeriodId: 1, IncludeNonEligibleAudit: true), CancellationToken.None);
        auditReport.Rows.Should().HaveCount(2);
        auditReport.Rows.Should().Contain(r => r.Code == "KPI-EXC" && r.Status.Contains("NonEligible: MaternityLeave"));
    }

    [Fact]
    public async Task SetAndBulkEligibilityCommands_ValidateAndApplyProratedAndOverrideChanges()
    {
        var bulkValidator = new BulkUpdateBscEligibilityValidator();
        var badBulk = bulkValidator.Validate(new BulkUpdateBscEligibilityCommand(
            1, ["00000001"], BscEligibilityStatus.PartiallyEligible, BscExclusionReason.None,
            new DateOnly(2026, 7, 1), new DateOnly(2026, 9, 30), 0, "   "));
        badBulk.IsValid.Should().BeFalse();
        badBulk.Errors.Should().Contain(e => e.PropertyName == nameof(BulkUpdateBscEligibilityCommand.ExclusionReason));
        badBulk.Errors.Should().Contain(e => e.PropertyName == nameof(BulkUpdateBscEligibilityCommand.ActiveDaysOverride));
        badBulk.Errors.Should().Contain(e => e.PropertyName == nameof(BulkUpdateBscEligibilityCommand.Justification));

        var period = ReportingPeriod.Create("FY26-Q1", "FY26 Q1", CycleFrequency.Quarterly, "FY 2026/27", new DateOnly(2026, 7, 1), new DateOnly(2026, 9, 30)).Value!;
        SetId(period, 1);

        var emp1 = Employee.Create("00000001", "Employee One", "e1@bsc.local", "Lead", 1, "FIN100", null, hireDate: new DateOnly(2020, 1, 1)).Value!;
        var emp2 = Employee.Create("00000002", "Employee Two", "e2@bsc.local", "Analyst", 1, "FIN100", "00000001", hireDate: new DateOnly(2020, 1, 1)).Value!;

        var readRepo = new StubReadRepo();
        readRepo.Periods.Add(period);
        readRepo.Employees.AddRange([emp1, emp2]);

        var eligRepo = new InMemoryEligibilityRepo();
        var uow = new FakeUnitOfWork();
        var user = new FakeCurrentUser();
        var handler = new BscEligibilityCommandHandlers(eligRepo, readRepo, uow, user);

        var setRes = await handler.Handle(new SetEmployeeBscEligibilityCommand(
            "1", 1, BscEligibilityStatus.PartiallyEligible, BscExclusionReason.SickLeave,
            new DateOnly(2026, 8, 16), new DateOnly(2026, 9, 30), 46, "Approved medical return-to-work proration."), CancellationToken.None);
        setRes.IsSuccess.Should().BeTrue();
        eligRepo.Items.Single(x => x.EmployeeId == "00000001").ProratedWeightFactor.Should().Be(0.5000m);

        var nonOverlap = await handler.Handle(new SetEmployeeBscEligibilityCommand(
            "1", 1, BscEligibilityStatus.Eligible, BscExclusionReason.None,
            new DateOnly(2025, 1, 1), new DateOnly(2025, 3, 31), 90, "Wrong year"), CancellationToken.None);
        nonOverlap.IsFailure.Should().BeTrue();

        var bulkRes = await handler.Handle(new BulkUpdateBscEligibilityCommand(
            1, ["1", "2"], BscEligibilityStatus.NonEligible, BscExclusionReason.ExtendedLeave,
            new DateOnly(2026, 7, 1), new DateOnly(2026, 9, 30), null, "Department training sabbatical."), CancellationToken.None);
        bulkRes.IsSuccess.Should().BeTrue();
        bulkRes.Value.Should().Be(2);
        eligRepo.Items.Should().OnlyContain(x => x.EligibilityStatus == BscEligibilityStatus.NonEligible && x.IsScoreLocked);

        var bulkMissing = await handler.Handle(new BulkUpdateBscEligibilityCommand(
            1, ["99999999"], BscEligibilityStatus.Eligible, BscExclusionReason.None,
            new DateOnly(2026, 7, 1), new DateOnly(2026, 9, 30), null, "Invalid ID check"), CancellationToken.None);
        bulkMissing.IsFailure.Should().BeTrue();
    }
}
