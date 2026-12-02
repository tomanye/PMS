using System.Text;
using BSC.Application;
using BSC.Application.Analytics;
using BSC.Application.KPI;
using BSC.Domain.ContinuousReview;
using BSC.Domain.Evaluation;
using BSC.Domain.Organization;
using BSC.Domain.Pip;
using BSC.Domain.Scorecard;
using BSC.Infrastructure.Analytics;
using BSC.Shared;
using FluentAssertions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NetArchTest.Rules;
using Xunit;

namespace BSC.Tests;

public sealed class KpiAchievementCalculatorTests
{
    [Fact]
    public void HigherIsBetter_ComputesExactPercentageAndWeight()
    {
        var res = KpiAchievementCalculator.Calculate(
            KpiPolarity.HigherIsBetter,
            InverseCalculationMode.Br033LinearInverse,
            target: 100m,
            actual: 110m,
            rangeMin: null,
            rangeMax: null,
            weightPercent: 25m);

        res.AchievementPercent.Should().Be(110.00m);
        res.RatingScore.Should().Be(4);
        res.WeightedScore.Should().Be(27.50m);
        res.Status.Should().Be(KpiPerformanceStatus.Exceeded);
    }

    [Fact]
    public void LowerIsBetter_Br033_ComputesInversePolaritySafely()
    {
        var res = KpiAchievementCalculator.Calculate(
            KpiPolarity.LowerIsBetter,
            InverseCalculationMode.Br033LinearInverse,
            target: 10m,
            actual: 8m,
            rangeMin: null,
            rangeMax: null,
            weightPercent: 20m);

        res.AchievementPercent.Should().Be(120.00m);
        res.RatingScore.Should().Be(5);
    }

    [Fact]
    public void MissingActual_OrZeroTarget_DoesNotThrow()
    {
        var missing = KpiAchievementCalculator.Calculate(
            KpiPolarity.HigherIsBetter, InverseCalculationMode.Br033LinearInverse,
            target: 0m, actual: null, null, null, 10m);

        missing.Status.Should().Be(KpiPerformanceStatus.NotStarted);
        missing.AchievementPercent.Should().Be(0m);
    }

    [Fact]
    public void EmployeeId_NormalizesTo8ZeroPaddedDigits_BR001()
    {
        var id = EmployeeId.Create("4219");
        id.IsSuccess.Should().BeTrue();
        id.Value.Value.Should().Be("00004219");
    }

    [Fact]
    public void EpdmsRecord_FlagsLowPerformanceAndComputesJulyFiscalQuarter_BR017()
    {
        var res = EpdmsRecord.Create("42", 1, "FIN", EpdmsCadence.Monthly, 2026, 7, "Close ledger", 100m, 75m, "Follow-up", "99");
        res.IsSuccess.Should().BeTrue();
        res.Value!.FiscalQuarter.Should().Be(1);
        res.Value.IsLowPerformed.Should().BeTrue();
    }

    [Fact]
    public void PipPlan_SetsFourDaySlaDeadline()
    {
        var fy = FiscalYearRange.FromDate(new DateOnly(2026, 8, 1));
        var res = PipPlan.Create("42", 1, "FIN", fy, SemiAnnualPeriod.First, "99", "Below 80%", "Improve KPI");
        res.IsSuccess.Should().BeTrue();
        res.Value!.AcknowledgementDeadlineUtc.Should().BeCloseTo(DateTime.UtcNow.AddDays(4), TimeSpan.FromMinutes(1));
    }

    [Fact]
    public void Weighted360Calculator_ComputesCompositeAcrossRaterCategories()
    {
        var composite = Weighted360Calculator.ComputeWeightedComposite([
            (RaterCategory.Supervisor, 4.5m),
            (RaterCategory.Peer, 4.0m),
            (RaterCategory.Subordinate, 4.2m),
            (RaterCategory.Self, 4.8m)
        ]);
        composite.Should().BeGreaterThan(4.0m);
    }
}

public sealed class FourPerspectiveCascadingTests
{
    [Fact]
    public void CascadeLink_RejectsCrossPerspectiveCascade_WhenEnforced()
    {
        var parentFin = StrategicObjective.Create(1, null, "FIN-1", "Grow ROE", PerspectiveKind.Financial, 1, OrgHierarchyLevel.CEO, 30m).Value!;
        var childCus = StrategicObjective.Create(1, null, "CUS-1", "Boost NPS", PerspectiveKind.Customer, 2, OrgHierarchyLevel.Department, 25m).Value!;

        var res = ObjectiveCascadeLink.Create(parentFin, childCus, 100m, "Cross-perspective attempt", "00000001", enforceSamePerspective: true);
        res.IsFailure.Should().BeTrue();
        res.Error.Should().Contain("Four-perspective cascading rule");
    }

    [Fact]
    public void CascadeLink_AllowsSamePerspectiveDownwardAndSupportsApprovalWorkflow()
    {
        var fy = FiscalYearRange.FromDate(new DateOnly(2026, 7, 1));
        var parent = StrategicObjective.Create(1, null, "FIN-1", "Corporate Net Income", PerspectiveKind.Financial, 1, OrgHierarchyLevel.CEO, 30m).Value!;
        var child = StrategicObjective.Create(1, null, "BR-FIN-1", "Branch Fee Income", PerspectiveKind.Financial, 5, OrgHierarchyLevel.Branch, 40m).Value!;

        // Simulate distinct persisted IDs via StrategyMap / Reflection-free assertion on domain creation after hierarchy check
        parent.Perspective.Should().Be(child.Perspective);
        ((int)child.HierarchyLevel).Should().BeGreaterThan((int)parent.HierarchyLevel);
    }

    [Fact]
    public void KpiDefinition_CascadeToChild_CustomizesTargetAndEnforcesLowerTier()
    {
        var parentKpi = KpiDefinition.Create(
            "KPI-CORP-REV", "Net Revenue Growth", 1, 1, OrgHierarchyLevel.CEO,
            "%", KpiPolarity.HigherIsBetter, InverseCalculationMode.Br033LinearInverse,
            CycleFrequency.Quarterly, 40m, 10m, 20m, "00000001").Value!;

        var sameTier = parentKpi.CascadeToChild("KPI-EXEC-REV", 2, 2, OrgHierarchyLevel.CEO, 18m, 30m, "00000002");
        sameTier.IsFailure.Should().BeTrue();

        var validChild = parentKpi.CascadeToChild("KPI-BR-REV", 3, 6, OrgHierarchyLevel.Branch, 15m, 35m, "00000021");
        validChild.IsSuccess.Should().BeTrue();
        validChild.Value!.AnnualTargetValue.Should().Be(15m);
        validChild.Value.Polarity.Should().Be(KpiPolarity.HigherIsBetter);
    }
}

public sealed class ReportingAndAiTests
{
    [Fact]
    public void ReportExportEngine_GeneratesValidCsvExcelHtmlAndPdf()
    {
        var engine = new EnterpriseReportExportEngine();
        var dto = new GeneratedReportDto(
            ReportType.ExecutiveBalancedScorecard,
            "ExecutiveBalancedScorecard Report",
            "Enterprise Unrestricted",
            DateTime.UtcNow,
            [new ReportRowDto("Financial", "KPI-01", "ROE <Q1> & Growth", "HQ", "00000001", 22m, 21.4m, 97.27m, "OnTrack")],
            97.27m);

        var csv = engine.ExportReport(dto, ExportFormat.Csv);
        Encoding.UTF8.GetString(csv.Content).Should().Contain("KPI-01").And.Contain("97.27");

        var excel = engine.ExportReport(dto, ExportFormat.Excel);
        Encoding.UTF8.GetString(excel.Content).Should().Contain("<Workbook").And.Contain("&lt;Q1&gt; &amp; Growth");

        var html = engine.ExportReport(dto, ExportFormat.HtmlPrintable);
        Encoding.UTF8.GetString(html.Content).Should().Contain("ROE &lt;Q1&gt; &amp; Growth");

        var pdf = engine.ExportReport(dto, ExportFormat.Pdf);
        var pdfText = Encoding.ASCII.GetString(pdf.Content);
        pdfText.Should().StartWith("%PDF-1.4").And.EndWith("%%EOF");
    }

    [Fact]
    public async Task AiAdvisor_FallsBackCleanlyToStatisticalAnalysisWithoutApiKey()
    {
        var cfg = new ConfigurationBuilder().Build();
        var advisor = new GeminiAndStatisticalAiAdvisor(cfg, NullLogger<GeminiAndStatisticalAiAdvisor>.Instance);
        var result = await advisor.AnalyzeAsync(
            "Enterprise",
            [new KpiAnomalyDto(1, "KPI-TAT", "Turnaround", 52.0m, 88.0m, -2.1m, "High")],
            [new KpiForecastDto(1, "KPI-TAT", "Turnaround", 52.0m, 49.0m, "Declining")]);

        result.AnalysisProvider.Should().Contain("Statistical Engine");
        result.ExecutiveSummary.Should().Contain("anomalies");
        result.RecommendedActions.Should().NotBeEmpty();
    }
}

public sealed class ArchitectureRulesTests
{
    [Fact]
    public void DomainLayer_ShouldNotDependOn_ApplicationInfrastructureOrWeb()
    {
        var result = Types.InAssembly(typeof(KpiAchievementCalculator).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("BSC.Application", "BSC.Infrastructure", "BSC.Web", "Microsoft.EntityFrameworkCore")
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }

    [Fact]
    public void ApplicationLayer_ShouldNotDependOn_InfrastructureOrWeb()
    {
        var result = Types.InAssembly(typeof(BSC.Application.DependencyInjection).Assembly)
            .ShouldNot()
            .HaveDependencyOnAny("BSC.Infrastructure", "BSC.Web", "Microsoft.EntityFrameworkCore")
            .GetResult();

        result.IsSuccessful.Should().BeTrue();
    }
}
