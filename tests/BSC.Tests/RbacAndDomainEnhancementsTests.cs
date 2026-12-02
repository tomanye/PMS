using BSC.Application.Governance;
using BSC.Domain.Governance;
using BSC.Domain.Organization;
using BSC.Domain.Scorecard;
using BSC.Shared;
using FluentAssertions;
using Xunit;

namespace BSC.Tests;

public sealed class RbacAndDomainEnhancementsTests
{
    [Fact]
    public void BscPermissions_CatalogIncludesGranularActionPermissions()
    {
        var keys = BscPermissions.Catalog.Select(c => c.Key).ToHashSet(StringComparer.Ordinal);

        keys.Should().Contain([
            BscPermissions.ObjectivesReject,
            BscPermissions.ObjectivesPrint,
            BscPermissions.InitiativesApprove,
            BscPermissions.InitiativesReject,
            BscPermissions.InitiativesExport,
            BscPermissions.InitiativesPrint,
            BscPermissions.SettingsManageSettings,
            BscPermissions.RbacManageSettings
        ]);
    }

    [Fact]
    public void BscPermissions_ResolveDashboardPersona_PrioritizesAdminThenManagerThenEmployee()
    {
        var adminPersona = BscPermissions.ResolveDashboardPersona(
            [PmsRoles.Manager],
            [BscPermissions.DashboardView, BscPermissions.SettingsManageSettings]);
        adminPersona.Should().Be("Admin");

        var managerPersona = BscPermissions.ResolveDashboardPersona(
            [PmsRoles.BranchManager],
            BscPermissions.GetDefaultPermissionsForRole(PmsRoles.BranchManager));
        managerPersona.Should().Be("Manager");

        var employeePersona = BscPermissions.ResolveDashboardPersona(
            [PmsRoles.NonManagementEmployee],
            BscPermissions.GetDefaultPermissionsForRole(PmsRoles.NonManagementEmployee));
        employeePersona.Should().Be("Employee");
    }

    [Fact]
    public void DefaultRolePermissions_SeparateExecutiveManagerAndEmployeeCapabilities()
    {
        var superAdmin = BscPermissions.GetDefaultPermissionsForRole(PmsRoles.SuperAdmin);
        var branchManager = BscPermissions.GetDefaultPermissionsForRole(PmsRoles.BranchManager);
        var employee = BscPermissions.GetDefaultPermissionsForRole(PmsRoles.NonManagementEmployee);

        superAdmin.Should().HaveCount(BscPermissions.Catalog.Count);
        branchManager.Should().Contain(BscPermissions.InitiativesApprove);
        branchManager.Should().Contain(BscPermissions.InitiativesReject);
        branchManager.Should().NotContain(BscPermissions.SettingsManageSettings);

        employee.Should().Contain(BscPermissions.DashboardView);
        employee.Should().NotContain(BscPermissions.ObjectivesCreate);
        employee.Should().NotContain(BscPermissions.InitiativesApprove);
        employee.Should().NotContain(BscPermissions.RbacManageSettings);
    }

    [Fact]
    public void StrategicObjective_ValidatesDatesAndTracksPriorityAndApprovalLifecycle()
    {
        var invalidDates = StrategicObjective.Create(
            1, null, "FIN-99", "Invalid Schedule", PerspectiveKind.Financial,
            1, OrgHierarchyLevel.Department, 20m,
            priority: StrategicPriority.High,
            startDate: new DateOnly(2026, 9, 1),
            endDate: new DateOnly(2026, 8, 15));
        invalidDates.IsFailure.Should().BeTrue();
        invalidDates.Error.Should().Contain("end date");

        var created = StrategicObjective.Create(
            1, null, "FIN-10", "Expand Digital Revenue", PerspectiveKind.Financial,
            2, OrgHierarchyLevel.Directorate, 25m,
            priority: StrategicPriority.High,
            startDate: new DateOnly(2026, 7, 1),
            endDate: new DateOnly(2027, 6, 30));
        created.IsSuccess.Should().BeTrue();

        var obj = created.Value!;
        obj.Priority.Should().Be(StrategicPriority.High);
        obj.ApprovalStatus.Should().Be(ApprovalStatus.Draft);

        obj.Approve("00001001", "Aligned with FY19 enterprise targets.");
        obj.ApprovalStatus.Should().Be(ApprovalStatus.Approved);
        obj.ReviewedBy.Should().Be("00001001");
        obj.ReviewedAtUtc.Should().NotBeNull();

        obj.Reject("00001001", "Revise quarterly milestone weighting.");
        obj.ApprovalStatus.Should().Be(ApprovalStatus.Rejected);
        obj.ReviewerComments.Should().Be("Revise quarterly milestone weighting.");
    }

    [Fact]
    public void KpiInitiative_TracksResponsibleOrgUnitPriorityAndApprovalWorkflow()
    {
        var invalid = KpiInitiative.Create(
            10, "INI-ERR", "Bad Dates",
            new DateOnly(2026, 10, 1), new DateOnly(2026, 9, 1),
            50000m, "00001001");
        invalid.IsFailure.Should().BeTrue();

        var res = KpiInitiative.Create(
            10, "INI-01", "Core Banking API Modernization",
            new DateOnly(2026, 7, 1), new DateOnly(2027, 3, 31),
            250000m, "00001005", "Modernize API gateway",
            responsibleOrgUnitId: 4,
            priority: StrategicPriority.Critical,
            status: InitiativeStatus.InProgress);
        res.IsSuccess.Should().BeTrue();

        var ini = res.Value!;
        ini.ResponsibleOrgUnitId.Should().Be(4);
        ini.Priority.Should().Be(StrategicPriority.Critical);
        ini.InitiativeStatus.Should().Be(InitiativeStatus.InProgress);
        ini.ApprovalStatus.Should().Be(ApprovalStatus.Draft);

        ini.Approve("00001001", "Budget cleared");
        ini.ApprovalStatus.Should().Be(ApprovalStatus.Approved);

        ini.Archive("00001001");
        ini.Status.Should().Be(RecordStatus.Inactive);
        ini.Restore("00001001");
        ini.Status.Should().Be(RecordStatus.Active);
    }

    [Fact]
    public void OrgUnit_MapsHierarchyTierToOrgUnitTypeAndRejectsSelfParent()
    {
        OrgUnitTypes.FromLevel(OrgHierarchyLevel.Directorate).Should().Be(OrgUnitTypes.Directorate);
        OrgUnitTypes.FromLevel(OrgHierarchyLevel.Department).Should().Be(OrgUnitTypes.Department);
        OrgUnitTypes.FromLevel(OrgHierarchyLevel.Team).Should().Be(OrgUnitTypes.Team);
        OrgUnitTypes.FromLevel(OrgHierarchyLevel.Branch).Should().Be(OrgUnitTypes.Branch);

        var unit = OrgUnit.Create(
            "DIR-IT", "Information Technology Directorate",
            OrgHierarchyLevel.Directorate, parentId: 1, costCenter: "IT01",
            headEmployeeId: "1002", location: "HQ Tower", isBranch: false).Value!;

        unit.OrgUnitType.Should().Be(OrgUnitTypes.Directorate);
        unit.HeadEmployeeId.Should().Be("00001002");

        var selfParent = unit.ReconfigureHierarchy(unit.Id, OrgHierarchyLevel.Directorate, null, "IT01", "SYSTEM");
        selfParent.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void GlobalAuditSanitizer_IdentifiesSensitiveKeysCaseInsensitively()
    {
        GlobalAuditSanitizer.IsSensitiveKey("password").Should().BeTrue();
        GlobalAuditSanitizer.IsSensitiveKey("NewPassword").Should().BeTrue();
        GlobalAuditSanitizer.IsSensitiveKey("initialPassword").Should().BeTrue();
        GlobalAuditSanitizer.IsSensitiveKey("__RequestVerificationToken").Should().BeTrue();
        GlobalAuditSanitizer.IsSensitiveKey("api_key").Should().BeTrue();
        GlobalAuditSanitizer.IsSensitiveKey("clientSecret").Should().BeTrue();
        GlobalAuditSanitizer.IsSensitiveKey("SecurityStamp").Should().BeTrue();
        GlobalAuditSanitizer.IsSensitiveKey("Authorization").Should().BeTrue();

        GlobalAuditSanitizer.IsSensitiveKey("objectiveTitle").Should().BeFalse();
        GlobalAuditSanitizer.IsSensitiveKey("userName").Should().BeFalse();
        GlobalAuditSanitizer.IsSensitiveKey("employeeId").Should().BeFalse();
        GlobalAuditSanitizer.IsSensitiveKey(null).Should().BeFalse();
    }

    [Fact]
    public void GlobalAuditSanitizer_RedactsNestedSensitiveFieldsAndPreservesSafeFields()
    {
        var payload = new
        {
            title = "Expand Digital Revenue",
            weight = 25.5m,
            password = "SuperSecretPassword!123",
            __RequestVerificationToken = "csrf-token-value",
            nested = new
            {
                accessToken = "jwt-abc-123",
                apiKey = "key-xyz",
                approved = true
            },
            items = new object[]
            {
                new { code = "KPI-1", secret = "hidden-secret" }
            }
        };

        var json = GlobalAuditSanitizer.SanitizeObjectToJson(payload);

        json.Should().NotBeNullOrWhiteSpace();
        json.Should().Contain("Expand Digital Revenue");
        json.Should().Contain("KPI-1");
        json.Should().Contain("[REDACTED]");
        json.Should().NotContain("SuperSecretPassword!123");
        json.Should().NotContain("csrf-token-value");
        json.Should().NotContain("jwt-abc-123");
        json.Should().NotContain("key-xyz");
        json.Should().NotContain("hidden-secret");

        var truncated = GlobalAuditSanitizer.SanitizeJsonString("{\"title\":\"abcdef\"}", maxLength: 10);
        truncated.Should().HaveLength(10);
    }

    [Fact]
    public void AuditLogEntry_AndComplianceContracts_ExposeExpectedDefaults()
    {
        var entry = new AuditLogEntry
        {
            ActorId = "00001001",
            UserName = "admin@bsc.local",
            ActionType = "Create",
            EntityName = "StrategicObjective",
            EntityKey = "FIN-10",
            Source = "UI",
            HttpMethod = "POST",
            RequestPath = "/BSC/Objectives/CreateJson",
            Module = "Objectives",
            Summary = "Created objective FIN-10",
            HttpStatusCode = 200,
            Succeeded = true,
            ClientIp = "127.0.0.1"
        };

        entry.Source.Should().Be("UI");
        entry.Succeeded.Should().BeTrue();
        entry.ActorId.Should().Be("00001001");
        entry.OccurredAtUtc.Should().BeCloseTo(DateTime.UtcNow, TimeSpan.FromSeconds(10));

        var request = new UiAuditRecordRequest(
            ActionType: "Export",
            EntityName: "AuditLogEntry",
            Module: "ComplianceAudit");
        request.Source.Should().Be("UI");
        request.Succeeded.Should().BeTrue();

        var query = new AuditComplianceQuery(ActorId: "00001001", ActionType: "Create");
        query.Take.Should().Be(250);
    }
}
