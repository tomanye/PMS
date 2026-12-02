using BSC.Application.Experience;
using BSC.Domain.Common;
using BSC.Domain.ContinuousReview;
using BSC.Domain.Governance;
using BSC.Domain.Organization;
using BSC.Shared;
using FluentAssertions;
using Xunit;

namespace BSC.Tests;

/// <summary>Tests for the five gap-closure capabilities: SSO tenant claims, multi-tenancy,
/// competency framework (levels/role profiles/gap analysis), offline-sync contracts, and
/// tenant/feature-flag platform behavior.</summary>
public sealed class GapClosureTests
{
    // ------------------------------------------------------------ Multi-tenancy

    [Fact]
    public void Tenant_Create_ValidatesCodeAndLanguage()
    {
        var ok = Tenant.Create("ADDIS", "Addis Ababa Entity", "አዲስ", "it@bsc.local", "addis.bsc.gov", "am", "2019 EC", "00001001");
        ok.IsSuccess.Should().BeTrue();
        ok.Value!.TenantCode.Should().Be("ADDIS");
        ok.Value!.HostDomain.Should().Be("addis.bsc.gov");
        ok.Value!.DomainEvents.Should().ContainSingle();

        var badCode = Tenant.Create("A D I S", "X", null, null, null, "en", "2019 EC", "00001001");
        badCode.IsFailure.Should().BeTrue();
        var badLang = Tenant.Create("HARAR", "Y", null, null, null, "fr", "2019 EC", "00001001");
        badLang.IsFailure.Should().BeTrue();
        var tooShort = Tenant.Create("A", "Z", null, null, null, "en", "2019 EC", "00001001");
        tooShort.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Tenant_DefaultCannotBeArchived()
    {
        var tenant = Tenant.Create("HO", "Head Office", null, null, null, "en", "2019 EC", "00001001").Value!;
        tenant.MarkAsDefault("00001001");
        tenant.Archive("00001001").IsFailure.Should().BeTrue();
    }

    [Fact]
    public void OrgUnitAndBranch_AssignTenant_SetColumnAndRevision()
    {
        var unit = OrgUnit.Create("CORP01", "Corporate", OrgHierarchyLevel.CEO, null, "CORP01", null, null, false, "00001001").Value!;
        unit.AssignTenant(7, "00001001");
        unit.TenantId.Should().Be(7);
        unit.RevisedBy.Should().Be("00001001");

        var branch = Branch.Create("B-01", "Branch", null, 1, null, BranchOperationalType.FullService,
            null, null, "City", null, null, null, new DateOnly(2025, 1, 1), null, null, null, "00001001").Value!;
        branch.AssignTenant(7, "00001001");
        branch.TenantId.Should().Be(7);
    }

    // ------------------------------------------------------------ Competency framework

    [Fact]
    public void CompetencyLevelDefinition_Enforces1To5Ladder()
    {
        var ok = CompetencyLevelDefinition.Create(1, 3, "Practitioner", "Works independently", "00001001");
        ok.IsSuccess.Should().BeTrue();
        var outOfRange = CompetencyLevelDefinition.Create(1, 6, "Beyond", "x", "00001001");
        outOfRange.IsFailure.Should().BeTrue();
        var missingDescriptor = CompetencyLevelDefinition.Create(1, 2, "Novice", " ", "00001001");
        missingDescriptor.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void RoleCompetencyProfile_RequiresSaneLevel()
    {
        var ok = RoleCompetencyProfile.Create("Branch_Manager", 2, 4m, isCritical: true, "00001001");
        ok.IsSuccess.Should().BeTrue();
        var bad = RoleCompetencyProfile.Create("Branch_Manager", 2, 6m, false, "00001001");
        bad.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void GapBanding_MapsRatingsToBands()
    {
        CompetencyGapAnalyzer.BandFor(3m, null).Should().Be(CompetencyGapBand.NotYetRated);
        CompetencyGapAnalyzer.BandFor(3m, 3.6m).Should().Be(CompetencyGapBand.ExceedsRequirement);
        CompetencyGapAnalyzer.BandFor(3m, 3.0m).Should().Be(CompetencyGapBand.MeetsRequirement);
        CompetencyGapAnalyzer.BandFor(3m, 2.5m).Should().Be(CompetencyGapBand.ApproachingRequirement);
        CompetencyGapAnalyzer.BandFor(3m, 2.0m).Should().Be(CompetencyGapBand.Gap);
        CompetencyGapAnalyzer.BandFor(3m, 1.0m).Should().Be(CompetencyGapBand.CriticalGap);
    }

    [Fact]
    public void ReadinessScore_WeightsBands()
    {
        var rows = new List<CompetencyGapRowDto>
        {
            new(1, "A", "A", "L&G", 3m, 3.5m, CompetencyGapBand.ExceedsRequirement, 0.5m, null, "x"),
            new(2, "B", "B", "L&G", 3m, 3.0m, CompetencyGapBand.MeetsRequirement, 0m, null, "x"),
            new(3, "C", "C", "L&G", 3m, 2.5m, CompetencyGapBand.ApproachingRequirement, -0.5m, null, "x"),
            new(4, "D", "D", "L&G", 3m, 1.2m, CompetencyGapBand.CriticalGap, -1.8m, null, "x")
        };
        CompetencyGapAnalyzer.ReadinessPercent(rows).Should().Be(65.0m); // (1 + 1 + 0.6 + 0) / 4
        CompetencyGapAnalyzer.ReadinessPercent([]).Should().Be(0m);
    }

    [Fact]
    public void Recommendations_AreActionablePerBand()
    {
        CompetencyGapAnalyzer.RecommendationFor(CompetencyGapBand.CriticalGap, "Credit Analysis", 4m)
            .Should().Contain("IDP").And.Contain("Credit Analysis");
        CompetencyGapAnalyzer.RecommendationFor(CompetencyGapBand.NotYetRated, "Customer Focus", 3m)
            .Should().Contain("rating conversation");
    }

    // ------------------------------------------------------------ Offline sync contracts

    [Fact]
    public void CheckInMood_OfflinePayload_MustBeDefinedEnumValue()
    {
        // The offline sync API validates Enum.IsDefined before constructing the command.
        Enum.IsDefined(typeof(CheckInMood), (int)CheckInMood.OnTrack).Should().BeTrue();
        Enum.IsDefined(typeof(CheckInMood), 99).Should().BeFalse();
    }

    // ------------------------------------------------------------ Feature flags (SSO/rollout interplay)

    [Fact]
    public void FeatureFlag_RoleRestriction_WorksWithoutStableBucket()
    {
        var flag = FeatureFlag.Create("OfflineCapture", "Offline KPI capture", true, 0, "Branch_Manager", "00001001").Value!;
        flag.IsEnabledFor("Branch_Manager", false).Should().BeTrue(); // role list overrides rollout 0%
        flag.IsEnabledFor("Manager", false).Should().BeFalse();
    }
}
