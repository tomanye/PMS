using System.Security.Claims;
using BSC.Domain.Analytics;
using BSC.Domain.Configuration;
using BSC.Domain.Evaluation;
using BSC.Domain.Governance;
using BSC.Domain.Organization;
using BSC.Domain.Scorecard;
using BSC.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.DependencyInjection;

namespace BSC.Infrastructure.Persistence;

public sealed class BscDesignTimeDbContextFactory : IDesignTimeDbContextFactory<BscDbContext>
{
    public BscDbContext CreateDbContext(string[] args)
    {
        var connStr = Environment.GetEnvironmentVariable("BSC_CONNECTION_STRING")
            ?? "Server=DESKTOP-2CSOA6J\\COREDB;Database=MainPMS;Trusted_Connection=True;TrustServerCertificate=True;MultipleActiveResultSets=true;Connect Timeout=30;Command Timeout=60";

        var opts = new DbContextOptionsBuilder<BscDbContext>()
            .UseSqlServer(connStr, sql => sql.MigrationsAssembly(typeof(BscDbContext).Assembly.FullName))
            .Options;

        // Design-time context has no request scope; an unresolved tenant context
        // keeps the query filters pass-through for migration generation.
        return new BscDbContext(opts, new BSC.Infrastructure.Platform.HttpTenantContext());
    }
}

public static class BscDatabaseSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<BscDbContext>();

        // Multi-tenancy seed: the enterprise default tenant (idempotent).
        if (!await db.Tenants.AnyAsync())
        {
            var tenant = Domain.Governance.Tenant.Create(
                "DEFAULT", "Head Office (Default)", null, null, null, "en", "2019 EC", "SYSTEM").Value!;
            tenant.MarkAsDefault("SYSTEM");
            await db.Tenants.AddAsync(tenant);
            await db.SaveChangesAsync();
        }
        var roleMgr = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();

        var userMgr = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var roleDescriptions = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [PmsRoles.SuperAdmin] = "Full enterprise system administrator and RBAC security policy owner.",
            [PmsRoles.CorporateHr] = "Corporate HR administrator managing appraisals, eligibility, PIPs, and RBAC.",
            [PmsRoles.CorporateVp] = "Corporate executive VP approving strategic maps, plans, and enterprise KPIs.",
            [PmsRoles.Director] = "Directorate head managing directorate scorecards, cascades, and approvals.",
            [PmsRoles.Manager] = "Department/Division manager tracking team KPIs and conducting appraisals.",
            [PmsRoles.BranchManager] = "Branch manager overseeing branch scorecards and KPI submissions.",
            [PmsRoles.TeamLeader] = "Team leader coordinating action plans, check-ins, and team execution.",
            [PmsRoles.DivisionalHrMgmt] = "Divisional HR management partner overseeing eligibility and reporting.",
            [PmsRoles.DivisionalHrNonMgmt] = "Divisional HR specialist supporting eligibility and employee records.",
            [PmsRoles.NonManagementEmployee] = "Individual contributor managing personal KPIs, EPDMS check-ins, and 360 feedback."
        };

        foreach (var (roleName, desc) in roleDescriptions)
        {
            var role = await roleMgr.FindByNameAsync(roleName);
            if (role is null)
            {
                role = new ApplicationRole { Name = roleName, Description = desc };
                await roleMgr.CreateAsync(role);
            }
            else if (string.IsNullOrWhiteSpace(role.Description))
            {
                role.Description = desc;
                await roleMgr.UpdateAsync(role);
            }

            var existingClaims = await roleMgr.GetClaimsAsync(role);
            var permissionClaims = existingClaims.Where(c => c.Type == BscClaimTypes.Permission).ToList();
            var requiredPermissions = string.Equals(roleName, PmsRoles.SuperAdmin, StringComparison.OrdinalIgnoreCase)
                ? BscPermissions.AllKeys
                : BscPermissions.GetDefaultPermissionsForRole(roleName);

            if (!requiredPermissions.All(permission => permissionClaims.Any(claim =>
                    string.Equals(claim.Value, permission, StringComparison.OrdinalIgnoreCase))))
            {
                foreach (var claim in permissionClaims)
                    await roleMgr.RemoveClaimAsync(role, claim);

                foreach (var perm in requiredPermissions)
                    await roleMgr.AddClaimAsync(role, new Claim(BscClaimTypes.Permission, perm));
            }
        }

        if (!await db.RatingScaleBands.AnyAsync(ct))
        {
            await db.RatingScaleBands.AddRangeAsync([
                new RatingScaleBand { Score = 1, MinPercentInclusive = null, MaxPercentInclusive = 59.99m, Label = "Unsatisfactory", ColorHex = "#dc2626" },
                new RatingScaleBand { Score = 2, MinPercentInclusive = 60.00m, MaxPercentInclusive = 79.99m, Label = "Needs Improvement", ColorHex = "#ea580c" },
                new RatingScaleBand { Score = 3, MinPercentInclusive = 80.00m, MaxPercentInclusive = 99.99m, Label = "Meets Expectations", ColorHex = "#2563eb" },
                new RatingScaleBand { Score = 4, MinPercentInclusive = 100.00m, MaxPercentInclusive = 114.99m, Label = "Exceeds Expectations", ColorHex = "#16a34a" },
                new RatingScaleBand { Score = 5, MinPercentInclusive = 115.00m, MaxPercentInclusive = null, Label = "Exceptional", ColorHex = "#0f766e" }
            ], ct);
        }

        var fy = FiscalYearRange.FromDate(new DateOnly(2026, 7, 1));
        if (!await db.ReportingPeriods.AnyAsync(ct))
        {
            var q1 = ReportingPeriod.Create("FY26-Q1", "FY 2026/27 Q1 (Jul-Sep)", CycleFrequency.Quarterly, fy.Label, new DateOnly(2026, 7, 1), new DateOnly(2026, 9, 30)).Value!;
            var q2 = ReportingPeriod.Create("FY26-Q2", "FY 2026/27 Q2 (Oct-Dec)", CycleFrequency.Quarterly, fy.Label, new DateOnly(2026, 10, 1), new DateOnly(2026, 12, 31)).Value!;
            await db.ReportingPeriods.AddRangeAsync([q1, q2], ct);
            await db.SaveChangesAsync(ct);
        }

        if (!await db.OrgUnits.AnyAsync(ct))
        {
            var ceo = OrgUnit.Create("CORP-CEO", "Office of the Chief Executive Officer", OrgHierarchyLevel.CEO, null, "CORP01", "00000001", "Headquarters", false).Value!;
            await db.OrgUnits.AddAsync(ceo, ct);
            await db.SaveChangesAsync(ct);

            var deputy = OrgUnit.Create("DEP-OPS", "Deputy CEO Operations", OrgHierarchyLevel.DeputyCEO, ceo.Id, "CORP02", "00000002", "Headquarters", false).Value!;
            var finDir = OrgUnit.Create("DIR-FIN", "Finance & Treasury Directorate", OrgHierarchyLevel.Directorate, ceo.Id, "FIN100", "00000010", "Headquarters", false).Value!;
            var retDir = OrgUnit.Create("DIR-RET", "Retail & Branch Banking Directorate", OrgHierarchyLevel.Directorate, ceo.Id, "RET200", "00000020", "Headquarters", false).Value!;
            await db.OrgUnits.AddRangeAsync([deputy, finDir, retDir], ct);
            await db.SaveChangesAsync(ct);

            var deptFpa = OrgUnit.Create("DEP-FPA", "Financial Planning & Analysis Dept", OrgHierarchyLevel.Department, finDir.Id, "FIN110", "00000011", "Headquarters", false).Value!;
            var brAddis = OrgUnit.Create("BR-ADD01", "Addis Ababa Main Branch", OrgHierarchyLevel.Branch, retDir.Id, "RET210", "00000021", "Addis Ababa", true).Value!;
            await db.OrgUnits.AddRangeAsync([deptFpa, brAddis], ct);
            await db.SaveChangesAsync(ct);

            var map = StrategyMap.Create(
                "ENT-BSC-FY26", "Enterprise Balanced Scorecard FY 2026/27",
                "Become the most resilient, customer-centric financial institution in the region.",
                "Deliver sustainable shareholder value through operational excellence and digital talent.",
                "Sustainable Growth & Digital Transformation",
                ceo.Id, "CORP01", OrgHierarchyLevel.CEO, fy, SemiAnnualPeriod.First, "00000001").Value!;
            await db.StrategyMaps.AddAsync(map, ct);
            await db.SaveChangesAsync(ct);

            var oFin = StrategicObjective.Create(map.Id, null, "FIN-O1", "Grow Risk-Adjusted Net Operating Income", PerspectiveKind.Financial, ceo.Id, OrgHierarchyLevel.CEO, 30m, "00000001").Value!;
            var oCus = StrategicObjective.Create(map.Id, null, "CUS-O1", "Elevate Omnichannel Customer Retention", PerspectiveKind.Customer, ceo.Id, OrgHierarchyLevel.CEO, 25m, "00000001").Value!;
            var oInt = StrategicObjective.Create(map.Id, null, "INT-O1", "Automate Core Credit & Settlement Cycle Time", PerspectiveKind.InternalProcess, ceo.Id, OrgHierarchyLevel.CEO, 25m, "00000002").Value!;
            var oLrn = StrategicObjective.Create(map.Id, null, "LRN-O1", "Build Enterprise Data & AI Engineering Capability", PerspectiveKind.LearningAndGrowth, ceo.Id, OrgHierarchyLevel.CEO, 20m, "00000002").Value!;
            var oBrFin = StrategicObjective.Create(map.Id, null, "BR-FIN1", "Expand Branch Deposit Mobilization & Fee Yield", PerspectiveKind.Financial, brAddis.Id, OrgHierarchyLevel.Branch, 40m, "00000021").Value!;
            await db.StrategicObjectives.AddRangeAsync([oFin, oCus, oInt, oLrn, oBrFin], ct);
            await db.SaveChangesAsync(ct);

            map.AddCauseLink(oLrn.Id, oInt.Id, "Skilled data engineers accelerate workflow automation", "SYSTEM");
            map.AddCauseLink(oInt.Id, oCus.Id, "Faster credit turnaround raises NPS and retention", "SYSTEM");
            map.AddCauseLink(oCus.Id, oFin.Id, "Retained primary-bank clients expand fee and NII growth", "SYSTEM");

            var cascade = ObjectiveCascadeLink.Create(oFin, oBrFin, 100m, "Direct branch contribution to enterprise operating income", "SYSTEM", enforceSamePerspective: true).Value!;
            cascade.Review(true, "00000001", "Approved corporate-to-branch financial cascade.");
            await db.ObjectiveCascadeLinks.AddAsync(cascade, ct);

            var kpiFin = KpiDefinition.Create("KPI-ROE", "Return on Equity (ROE)", oFin.Id, ceo.Id, OrgHierarchyLevel.CEO, "%", KpiPolarity.HigherIsBetter, InverseCalculationMode.Br033LinearInverse, CycleFrequency.Quarterly, 50m, 18m, 22m, "00000001").Value!;
            var kpiTat = KpiDefinition.Create("KPI-TAT", "Credit Approval Turnaround Days", oInt.Id, ceo.Id, OrgHierarchyLevel.CEO, "Days", KpiPolarity.LowerIsBetter, InverseCalculationMode.Br033LinearInverse, CycleFrequency.Quarterly, 50m, 6m, 3m, "00000002").Value!;
            var kpiBr = KpiDefinition.Create("KPI-BR-DEP", "Branch Net Deposit Growth", oBrFin.Id, brAddis.Id, OrgHierarchyLevel.Branch, "ETB M", KpiPolarity.HigherIsBetter, InverseCalculationMode.Br033LinearInverse, CycleFrequency.Quarterly, 100m, 120m, 150m, "00000021", parentKpiId: kpiFin.Id).Value!;
            await db.KpiDefinitions.AddRangeAsync([kpiFin, kpiTat, kpiBr], ct);
            await db.SaveChangesAsync(ct);

            var firstPeriodId = await db.ReportingPeriods.OrderBy(p => p.StartDate).Select(p => p.Id).FirstAsync(ct);
            await db.KpiPerformanceRecords.AddRangeAsync([
                KpiPerformanceRecord.SubmitActual(kpiFin, firstPeriodId, 22m, 21.4m, null, "Audited Q1 ROE", "00000001").Value!,
                KpiPerformanceRecord.SubmitActual(kpiTat, firstPeriodId, 3m, 2.7m, null, "Automated credit workflow", "00000002").Value!,
                KpiPerformanceRecord.SubmitActual(kpiBr, firstPeriodId, 150m, 138m, null, "Q1 branch mobilization", "00000021").Value!
            ], ct);

            var tpl = ReportTemplate.Create("Quarterly Executive Scorecard", ReportType.ExecutiveBalancedScorecard, null, null, null, null, null, "Perspective", "WeightedAverage", "00000001", true).Value!;
            await db.ReportTemplates.AddAsync(tpl, ct);

            // Seed realistic employees and initial Q1 eligibility evaluation across lifecycle rules
            var empCeo = Employee.Create("00000001", "Selamawit Bekele", "selamawit.bekele@bsc.local", "Chief Executive Officer", ceo.Id, "CORP01", null, OrgHierarchyLevel.CEO, "SYSTEM", new DateOnly(2020, 1, 15)).Value!;
            var empFp = Employee.Create("00000011", "Dawit Tesfaye", "dawit.tesfaye@bsc.local", "FP&A Lead", deptFpa.Id, "FIN110", "00000010", OrgHierarchyLevel.Department, "SYSTEM", new DateOnly(2023, 3, 1)).Value!;
            var empHire = Employee.Create("00000022", "Hanna Girma", "hanna.girma@bsc.local", "Senior Credit Analyst", brAddis.Id, "RET210", "00000021", OrgHierarchyLevel.Individual, "SYSTEM", new DateOnly(2026, 8, 15)).Value!;
            var empMat = Employee.Create("00000023", "Meron Alemu", "meron.alemu@bsc.local", "Branch Operations Officer", brAddis.Id, "RET210", "00000021", OrgHierarchyLevel.Individual, "SYSTEM", new DateOnly(2022, 6, 1), EmployeeLifecycleStatus.MaternityLeave, null, new DateOnly(2026, 7, 1), new DateOnly(2026, 10, 15)).Value!;
            var empSick = Employee.Create("00000024", "Yohannes Tadesse", "yohannes.tadesse@bsc.local", "Treasury Specialist", finDir.Id, "FIN100", "00000010", OrgHierarchyLevel.Individual, "SYSTEM", new DateOnly(2021, 9, 10), EmployeeLifecycleStatus.SickLeave, null, new DateOnly(2026, 7, 5), new DateOnly(2026, 9, 25)).Value!;
            var empSep = Employee.Create("00000025", "Abebe Kebede", "abebe.kebede@bsc.local", "Relationship Manager", retDir.Id, "RET200", "00000020", OrgHierarchyLevel.Individual, "SYSTEM", new DateOnly(2019, 11, 1), EmployeeLifecycleStatus.Separated, new DateOnly(2026, 7, 12)).Value!;

            var seededEmployees = new[] { empCeo, empFp, empHire, empMat, empSick, empSep };
            await db.Employees.AddRangeAsync(seededEmployees, ct);
            await db.SaveChangesAsync(ct);

            var firstPeriod = await db.ReportingPeriods.FirstAsync(p => p.Id == firstPeriodId, ct);
            var seededEligibilities = seededEmployees.Select(emp =>
            {
                var outcome = BscEligibilityPolicy.Evaluate(emp, firstPeriod);
                return EmployeeBscEligibility.Create(
                    emp.EmployeeId, firstPeriod.Id, emp.OrgUnitId, emp.CostCenter,
                    outcome.Status, outcome.Reason, outcome.EffectiveFrom, outcome.EffectiveTo,
                    outcome.ActiveDaysInPeriod, outcome.TotalPeriodDays, outcome.Justification,
                    "00000001", isSystemDerived: true, actorId: "SYSTEM").Value!;
            }).ToList();

            await db.EmployeeBscEligibilities.AddRangeAsync(seededEligibilities, ct);
        }

        await SeedEnterpriseSettingsAndHolidaysAsync(db, ct);
        await SeedPlan2019BaselineAsync(db, ct);
        await SeedDefaultUsersAsync(db, userMgr, ct);
        await db.SaveChangesAsync(ct);
    }

    private static async Task SeedDefaultUsersAsync(BscDbContext db, UserManager<ApplicationUser> userMgr, CancellationToken ct)
    {
        var ceo = await db.OrgUnits.FirstOrDefaultAsync(u => u.Code == "CORP-CEO", ct)
            ?? await db.OrgUnits.OrderBy(u => u.HierarchyLevel).FirstOrDefaultAsync(ct);
        var deptFpa = await db.OrgUnits.FirstOrDefaultAsync(u => u.Code == "DEP-FPA", ct) ?? ceo;
        var brAddis = await db.OrgUnits.FirstOrDefaultAsync(u => u.Code == "BR-ADD01", ct) ?? ceo;
        if (ceo is null) return;

        // Ensure Employee master records exist for administrative & branch roles
        if (!await db.Employees.AnyAsync(e => e.EmployeeId == "00000099", ct))
        {
            await db.Employees.AddAsync(
                Employee.Create("00000099", "System Administrator", "admin@bsc.local", "Enterprise BSC Administrator",
                    ceo.Id, ceo.CostCenter, null, OrgHierarchyLevel.CEO, "SYSTEM", new DateOnly(2020, 1, 1)).Value!,
                ct);
        }
        if (!await db.Employees.AnyAsync(e => e.EmployeeId == "00000098", ct))
        {
            await db.Employees.AddAsync(
                Employee.Create("00000098", "Tigist Mekonnen", "hr@bsc.local", "Corporate HR Director",
                    ceo.Id, ceo.CostCenter, "00000001", OrgHierarchyLevel.Directorate, "SYSTEM", new DateOnly(2021, 2, 1)).Value!,
                ct);
        }
        if (!await db.Employees.AnyAsync(e => e.EmployeeId == "00000021", ct))
        {
            await db.Employees.AddAsync(
                Employee.Create("00000021", "Bereket Haile", "branch@bsc.local", "Addis Ababa Branch Manager",
                    brAddis!.Id, brAddis.CostCenter, "00000001", OrgHierarchyLevel.Branch, "SYSTEM", new DateOnly(2021, 5, 10)).Value!,
                ct);
        }
        await db.SaveChangesAsync(ct);

        var defaultPassword = Environment.GetEnvironmentVariable("BSC_SEED_PASSWORD");
        if (string.IsNullOrWhiteSpace(defaultPassword))
            defaultPassword = "Bsc@2026!Admin";

        var accounts = new[]
        {
            (EmpId: "00000099", Email: "admin@bsc.local", FullName: "System Administrator", OrgId: ceo.Id, Cc: ceo.CostCenter, Roles: new[] { PmsRoles.SuperAdmin }),
            (EmpId: "00000098", Email: "hr@bsc.local", FullName: "Tigist Mekonnen", OrgId: ceo.Id, Cc: ceo.CostCenter, Roles: new[] { PmsRoles.CorporateHr }),
            (EmpId: "00000001", Email: "selamawit.bekele@bsc.local", FullName: "Selamawit Bekele", OrgId: ceo.Id, Cc: ceo.CostCenter, Roles: new[] { PmsRoles.CorporateVp }),
            (EmpId: "00000011", Email: "dawit.tesfaye@bsc.local", FullName: "Dawit Tesfaye", OrgId: deptFpa!.Id, Cc: deptFpa.CostCenter, Roles: new[] { PmsRoles.Director }),
            (EmpId: "00000021", Email: "branch@bsc.local", FullName: "Bereket Haile", OrgId: brAddis!.Id, Cc: brAddis.CostCenter, Roles: new[] { PmsRoles.BranchManager }),
            (EmpId: "00000022", Email: "hanna.girma@bsc.local", FullName: "Hanna Girma", OrgId: brAddis.Id, Cc: brAddis.CostCenter, Roles: new[] { PmsRoles.NonManagementEmployee })
        };

        foreach (var acct in accounts)
        {
            var existing = await userMgr.FindByEmailAsync(acct.Email);
            if (existing is null)
            {
                var user = new ApplicationUser
                {
                    UserName = acct.Email,
                    Email = acct.Email,
                    EmployeeId = acct.EmpId,
                    FullName = acct.FullName,
                    OrgUnitId = acct.OrgId,
                    CostCenter = acct.Cc,
                    EmailConfirmed = true,
                    LockoutEnabled = true
                };
                var created = await userMgr.CreateAsync(user, defaultPassword);
                if (created.Succeeded)
                    await userMgr.AddToRolesAsync(user, acct.Roles);
            }
            else
            {
                var currentRoles = await userMgr.GetRolesAsync(existing);

                foreach (var missingRole in acct.Roles.Where(role =>
                             !currentRoles.Contains(role, StringComparer.OrdinalIgnoreCase)))
                {
                    await userMgr.AddToRoleAsync(existing, missingRole);
                }

                existing.EmployeeId = acct.EmpId;
                existing.FullName = acct.FullName;
                existing.OrgUnitId = acct.OrgId;
                existing.CostCenter = acct.Cc;
                existing.EmailConfirmed = true;
                existing.LockoutEnd = null;
                await userMgr.UpdateAsync(existing);
            }
        }
    }

    private static async Task SeedEnterpriseSettingsAndHolidaysAsync(BscDbContext db, CancellationToken ct)
    {
        if (!await db.EnterpriseSystemSettings.AnyAsync(ct))
        {
            await db.EnterpriseSystemSettings.AddAsync(EnterpriseSystemSettings.CreateDefault("SYSTEM"), ct);
        }

        if (!await db.EthiopianHolidays.AnyAsync(ct))
        {
            var holidays = EthiopianCalendarEngine.GetDefaultHolidays()
                .Select(h => EthiopianHolidayConfig.Create(h.NameAm, h.NameEn, h.EthMonth, h.EthDay, h.IsPublicHoliday, h.Notes, "SYSTEM").Value!)
                .ToList();
            await db.EthiopianHolidays.AddRangeAsync(holidays, ct);
        }
    }

    private static async Task SeedPlan2019BaselineAsync(BscDbContext db, CancellationToken ct)
    {
        if (await db.PlanningCycles.AnyAsync(c => c.CycleCode == "PLAN-2019-EC", ct))
            return;

        var ceoUnit = await db.OrgUnits.FirstOrDefaultAsync(u => u.HierarchyLevel == OrgHierarchyLevel.CEO, ct);
        var finDir = await db.OrgUnits.FirstOrDefaultAsync(u => u.Code == "DIR-FIN", ct) ?? ceoUnit;
        var retDir = await db.OrgUnits.FirstOrDefaultAsync(u => u.Code == "DIR-RET", ct) ?? finDir;
        var deptFpa = await db.OrgUnits.FirstOrDefaultAsync(u => u.Code == "DEP-FPA", ct) ?? finDir;
        if (ceoUnit is null) return;

        var teamUnit = await db.OrgUnits.FirstOrDefaultAsync(u => u.HierarchyLevel == OrgHierarchyLevel.Team, ct);
        if (teamUnit is null && deptFpa is not null)
        {
            teamUnit = OrgUnit.Create("TM-PROC", "Supply & Process Excellence Team", OrgHierarchyLevel.Team, deptFpa.Id, "FIN112", "00000011", "Headquarters", false).Value!;
            await db.OrgUnits.AddAsync(teamUnit, ct);
            await db.SaveChangesAsync(ct);
        }

        var cycle = PlanningCycle.Create(
            "PLAN-2019-EC",
            "የ2019 ዓ.ም (1/11/2017 – 30/10/2018 ዓ.ም) ስትራቴጂክ ሚዛናዊ የውጤት ካርድ ዕቅድ",
            "Manual BSC Plan 2019 Baseline (1/11/2017 – 30/10/2018 EC)",
            "1/11/2017 – 30/10/2018 ዓ.ም (Plan 2019)",
            new DateOnly(2025, 7, 8),
            new DateOnly(2026, 7, 7),
            isMultiYear: false,
            actorId: "SYSTEM").Value!;
        cycle.TransitionTo(PlanWorkflowStatus.InReview, "00000001", null, "Initial Plan 2019 submission");
        cycle.TransitionTo(PlanWorkflowStatus.Approved, "00000001", null, "Board approved 20/20/40/20 weights & 9 corporate objectives");
        cycle.TransitionTo(PlanWorkflowStatus.Published, "00000001", "{\"baseline\":\"Plan 2019 (2).xlsx\",\"objectives\":9}", "Published baseline");
        await db.PlanningCycles.AddAsync(cycle, ct);
        await db.SaveChangesAsync(ct);

        var fy2019 = new FiscalYearRange(new DateOnly(2025, 7, 8), new DateOnly(2026, 7, 7));
        var map2019 = StrategyMap.Create(
            "PLAN-2019-MAP",
            "2019 Strategic Balanced Scorecard (Plan 2019 Baseline)",
            "Deliver reliable public service & operational sustainability across all 4 BSC perspectives.",
            "Translate the 9 corporate strategic objectives into Directorate, Team, and Individual execution.",
            "አገልግሎት አሰጣጥ፣ ፋይናንስ ቀጣይነት፣ የውስጥ አሰራር ልህቀት እና የሰው ሃብት ልማት",
            ceoUnit.Id, ceoUnit.CostCenter, OrgHierarchyLevel.CEO, fy2019, SemiAnnualPeriod.First, "00000001").Value!;
        map2019.SetBilingualPlanContext(
            "የ2019 ዓ.ም ስትራቴጂክ የውጤት ካርድ (1/11/2017 – 30/10/2018 ዓ.ም)",
            "ዘመናዊ፣ ተገልጋይ ተኮር እና ውጤታማ ተቋማዊ አፈጻጸም",
            "የዕቅድ 2019 ዘጠኝ ስትራቴጂክ ዓላማዎችን ከዳይሬክቶሬት እስከ ግለሰብ በተዋረድ መተግበር",
            cycle.Id,
            "2019 EC",
            PlanWorkflowStatus.Published);
        await db.StrategyMaps.AddAsync(map2019, ct);
        await db.SaveChangesAsync(ct);

        // Classical 4 BSC Perspectives (20 / 20 / 40 / 20)
        var weights = new[]
        {
            PerspectiveWeightConfig.Create(map2019.Id, null, PerspectiveKind.Customer, 20m, true, "SYSTEM").Value!,
            PerspectiveWeightConfig.Create(map2019.Id, null, PerspectiveKind.Financial, 20m, true, "SYSTEM").Value!,
            PerspectiveWeightConfig.Create(map2019.Id, null, PerspectiveKind.InternalProcess, 40m, true, "SYSTEM").Value!,
            PerspectiveWeightConfig.Create(map2019.Id, null, PerspectiveKind.LearningAndGrowth, 20m, true, "SYSTEM").Value!
        };
        await db.PerspectiveWeights.AddRangeAsync(weights, ct);

        // 9 Corporate Strategic Objectives across the 4 BSC Perspectives (total weight = 100%)
        // Customer (20%)
        var oCus1 = StrategicObjective.Create(map2019.Id, null, "P19-CUS-01", "Enhance Stakeholder & Customer Satisfaction (10%)", PerspectiveKind.Customer, ceoUnit.Id, OrgHierarchyLevel.CEO, 10m, "00000001").Value!;
        oCus1.SetBilingualMetadata("የተገልጋይ እርካታና አገልግሎት ተደራሽነት ማሳደግ", "ተገልጋይ ተኮር አገልግሎትን በጥራትና በፍጥነት መስጠት", "ሁሉም");

        var oCus2 = StrategicObjective.Create(map2019.Id, null, "P19-CUS-02", "Expand Digital Service Charter & Complaint Resolution (10%)", PerspectiveKind.Customer, ceoUnit.Id, OrgHierarchyLevel.CEO, 10m, "00000001").Value!;
        oCus2.SetBilingualMetadata("የተገልጋይ ቅሬታ አፈታት እና የአገልግሎት ስታንዳርድ ማጠናከር", "የአገልግሎት ቻርተር መተግበርና የቅሬታ ምላሽ ፍጥነት ማሻሻል", "ሁሉም");

        // Financial (20%)
        var oFin1 = StrategicObjective.Create(map2019.Id, null, "P19-FIN-01", "Increase Internal Revenue & Resource Mobilization (12%)", PerspectiveKind.Financial, ceoUnit.Id, OrgHierarchyLevel.CEO, 12m, "00000001").Value!;
        oFin1.SetBilingualMetadata("የውስጥ ገቢ ማሳደግ እና የፋይናንስ ቀጣይነት ማጠናከር", "ከተለያዩ የገቢ ምንጮች ገቢ ማሰባሰብ እና ራስን መቻል", "ሲሳይ");

        var oFin2 = StrategicObjective.Create(map2019.Id, null, "P19-FIN-02", "Optimize Budget Utilization & Cost-to-Income Ratio (8%)", PerspectiveKind.Financial, ceoUnit.Id, OrgHierarchyLevel.CEO, 8m, "00000001").Value!;
        oFin2.SetBilingualMetadata("የበጀት አጠቃቀም ውጤታማነትና የወጪ ቁጠባ ማሻሻል", "የተመደበውን በጀት በዕቅድና በቁጠባ መጠቀም", "ሲሳይ");

        // Internal Business Process (40%)
        var oInt1 = StrategicObjective.Create(map2019.Id, null, "P19-INT-01", "Modernize Core Business Processes & Turnaround Time (15%)", PerspectiveKind.InternalProcess, ceoUnit.Id, OrgHierarchyLevel.CEO, 15m, "00000001").Value!;
        oInt1.SetBilingualMetadata("የውስጥ አሰራር ቅልጥፍናና የአገልግሎት ጊዜ ማሻሻል", "ዋና ዋና የስራ ሂደቶችን ማዘመንና የአገልግሎት ጊዜን መቀነስ", "ሸዋ");

        var oInt2 = StrategicObjective.Create(map2019.Id, null, "P19-INT-02", "Strengthen Supply Chain, Procurement & Asset Reliability (15%)", PerspectiveKind.InternalProcess, ceoUnit.Id, OrgHierarchyLevel.CEO, 15m, "00000001").Value!;
        oInt2.SetBilingualMetadata("የግዥ፣ አቅርቦትና ንብረት አስተዳደር ስርዓት ማጠናከር", "ቀልጣፋ ግዥና የአቅርቦት ሰንሰለት አስተማማኝነት ማረጋገጥ", "ማንያዘሃል");

        var oInt3 = StrategicObjective.Create(map2019.Id, null, "P19-INT-03", "Accelerate Digital Automation, Data Quality & Compliance (10%)", PerspectiveKind.InternalProcess, ceoUnit.Id, OrgHierarchyLevel.CEO, 10m, "00000001").Value!;
        oInt3.SetBilingualMetadata("ዲጂታል ቴክኖሎጂ፣ የመረጃ ጥራትና የአሰራር ህጋዊነት ማረጋገጥ", "የስራ ሂደቶችን በቴክኖሎጂ መደገፍ እና የውስጥ ቁጥጥር ማጠናከር", "ሸዋ");

        // Learning & Growth (20%)
        var oLrn1 = StrategicObjective.Create(map2019.Id, null, "P19-LRN-01", "Build Workforce Competency & Digital Capacity (12%)", PerspectiveKind.LearningAndGrowth, ceoUnit.Id, OrgHierarchyLevel.CEO, 12m, "00000001").Value!;
        oLrn1.SetBilingualMetadata("የሰው ሃብት አቅም ግንባታ እና ዲጂታል ክህሎት ማሳደግ", "ተከታታይ ስልጠና እና የሙያ ብቃት ማጎልበት", "ሽዋ ወይን");

        var oLrn2 = StrategicObjective.Create(map2019.Id, null, "P19-LRN-02", "Strengthen Leadership, Culture & Performance Governance (8%)", PerspectiveKind.LearningAndGrowth, ceoUnit.Id, OrgHierarchyLevel.CEO, 8m, "00000001").Value!;
        oLrn2.SetBilingualMetadata("የአመራር ብቃት፣ የስራ ባህልና ተጠያቂነት ማጠናከር", "ግልጽ የአፈጻጸም ምዘናና የሰራተኛ ተሳትፎ ማሳደግ", "አምባዬ");

        // Cascaded Directorate, Team, and Individual Objectives
        var oIntDir = StrategicObjective.Create(map2019.Id, null, "P19-DIR-INT", "Directorate Process Automation & Turnaround Reduction", PerspectiveKind.InternalProcess, finDir!.Id, OrgHierarchyLevel.Directorate, 40m, "00000011").Value!;
        oIntDir.SetBilingualMetadata("የዳይሬክቶሬት የውስጥ አሰራር ማዘመን", "በዳይሬክቶሬት ደረጃ የስራ ሂደት ማሳጠር", "ማንያዘሃል");

        var oCusDir = StrategicObjective.Create(map2019.Id, null, "P19-DIR-CUS", "Directorate Service Delivery & Client Experience", PerspectiveKind.Customer, retDir!.Id, OrgHierarchyLevel.Directorate, 20m, "00000021").Value!;
        oCusDir.SetBilingualMetadata("የዳይሬክቶሬት የተገልጋይ አገልግሎት ልህቀት", "በቅርንጫፍ እና በዳይሬክቶሬት ደረጃ የተገልጋይ እርካታ", "ሁሉም");

        var oIntTeam = StrategicObjective.Create(map2019.Id, null, "P19-TM-INT", "Team Quarterly SLA & Request Processing Compliance", PerspectiveKind.InternalProcess, teamUnit!.Id, OrgHierarchyLevel.Team, 40m, "00000011").Value!;
        oIntTeam.SetBilingualMetadata("የቡድን የአገልግሎት ጊዜ እና የጥራት ደረጃ መጠበቅ", "የቡድን አፈጻጸም ክትትል", "አምባዬ");

        var oIntInd = StrategicObjective.Create(map2019.Id, null, "P19-IND-INT", "Individual Specialist Cycle-Time & Delivery Execution", PerspectiveKind.InternalProcess, teamUnit.Id, OrgHierarchyLevel.Individual, 40m, "00000022").Value!;
        oIntInd.SetBilingualMetadata("የግለሰብ ባለሙያ የዕለት ተዕለት አሰራር ውጤታማነት", "የግለሰብ ዒላማ አፈጻጸም", "አምባዬ");

        await db.StrategicObjectives.AddRangeAsync(
            [oCus1, oCus2, oFin1, oFin2, oInt1, oInt2, oInt3, oLrn1, oLrn2, oIntDir, oCusDir, oIntTeam, oIntInd],
            ct);
        await db.SaveChangesAsync(ct);

        // Cascade Organization -> Directorate -> Team -> Individual
        var c1 = ObjectiveCascadeLink.Create(oInt1, oIntDir, 100m, "Corporate to Directorate process cascade", "SYSTEM").Value!;
        c1.Review(true, "00000001", "Approved 2019 EC Cascade");
        var cCus = ObjectiveCascadeLink.Create(oCus1, oCusDir, 100m, "Corporate to Directorate customer cascade", "SYSTEM").Value!;
        cCus.Review(true, "00000001", "Approved Customer Cascade");
        var c2 = ObjectiveCascadeLink.Create(oIntDir, oIntTeam, 100m, "Directorate to Team cascade", "SYSTEM").Value!;
        c2.Review(true, "00000011", "Approved Team Cascade");
        var c3 = ObjectiveCascadeLink.Create(oIntTeam, oIntInd, 100m, "Team to Individual cascade", "SYSTEM").Value!;
        c3.Review(true, "00000011", "Approved Individual Cascade");
        await db.ObjectiveCascadeLinks.AddRangeAsync([c1, cCus, c2, c3], ct);

        // Initiatives from Plan 2019 across objectives
        var iCus = KpiInitiative.Create(oCus1.Id, "P19-INI-CUS", "የተገልጋይ አስተያየት መቀበያ እና የአገልግሎት ስታንዳርድ ትግበራ", new DateOnly(2025, 7, 8), new DateOnly(2026, 7, 7), 450000m, null, "Stakeholder feedback & service charter").Value!;
        iCus.SetBilingualOwner("የተገልጋይ አስተያየት መቀበያ እና የአገልግሎት ስታንዳርድ ትግበራ", "ሁሉም");
        var iFin = KpiInitiative.Create(oFin1.Id, "P19-INI-FIN", "የውስጥ ገቢ ማስፋፊያና የበጀት ክትትል ዲጂታል ስርዓት", new DateOnly(2025, 7, 8), new DateOnly(2026, 7, 7), 620000m, null, "Revenue diversification & budget governance").Value!;
        iFin.SetBilingualOwner("የውስጥ ገቢ ማስፋፊያና የበጀት ክትትል ዲጂታል ስርዓት", "ሲሳይ");
        var iInt = KpiInitiative.Create(oInt1.Id, "P19-INI-INT", "የስራ ሂደቶችን ዲጂታል ማድረግ እና የአገልግሎት ጊዜ መቀነስ", new DateOnly(2025, 7, 8), new DateOnly(2026, 7, 7), 1200000m, null, "Core workflow digitization").Value!;
        iInt.SetBilingualOwner("የስራ ሂደቶችን ዲጂታል ማድረግ እና የአገልግሎት ጊዜ መቀነስ", "ሸዋ");
        var iLrn = KpiInitiative.Create(oLrn1.Id, "P19-INI-LRN", "የሰራተኞች የቴክኖሎጂና የአመራር ስልጠና ፕሮግራም", new DateOnly(2025, 7, 8), new DateOnly(2026, 7, 7), 380000m, null, "Capability & leadership academy").Value!;
        iLrn.SetBilingualOwner("የሰራተኞች የቴክኖሎጂና የአመራር ስልጠና ፕሮግራም", "ሽዋ ወይን");
        await db.Initiatives.AddRangeAsync([iCus, iFin, iInt, iLrn], ct);

        // KPIs covering all 9 corporate objectives, all 9 measurement types & 3 polarities
        var kCus1 = KpiDefinition.Create("P19-KPI-CUS01", "Customer Satisfaction Index (%)", oCus1.Id, ceoUnit.Id, OrgHierarchyLevel.CEO, "%", KpiPolarity.HigherIsBetter, InverseCalculationMode.RatioInverse, CycleFrequency.Quarterly, 10m, 78m, 92m, "00000001").Value!;
        kCus1.ConfigureAdvancedMeasurement("የተገልጋይ እርካታ መጠን (%)", KpiMeasurementType.Percentage, KpiAggregationMethod.NumeratorDenominator, 2, 0m, 100m, "(NUMERATOR / DENOMINATOR) * 100", "Satisfied Respondents", "Total Surveyed", "ሁሉም", true, "SYSTEM");

        var kCus2 = KpiDefinition.Create("P19-KPI-CUS02", "Resolved Service Complaints (Count)", oCus2.Id, ceoUnit.Id, OrgHierarchyLevel.CEO, "Count", KpiPolarity.HigherIsBetter, InverseCalculationMode.RatioInverse, CycleFrequency.Quarterly, 10m, 420m, 650m, "00000001").Value!;
        kCus2.ConfigureAdvancedMeasurement("በወቅቱ የተፈቱ የተገልጋይ ቅሬታዎች (ብዛት)", KpiMeasurementType.QuantityVolume, KpiAggregationMethod.Sum, 0, 0m, null, null, null, null, "ሁሉም", true, "SYSTEM");

        var kFin1 = KpiDefinition.Create("P19-KPI-FIN01", "Internal Revenue Mobilization (ETB M)", oFin1.Id, ceoUnit.Id, OrgHierarchyLevel.CEO, "ETB M", KpiPolarity.HigherIsBetter, InverseCalculationMode.RatioInverse, CycleFrequency.Quarterly, 12m, 120m, 160m, "00000001").Value!;
        kFin1.ConfigureAdvancedMeasurement("የውስጥ ገቢ ማሳደግ (ሚሊዮን ብር)", KpiMeasurementType.CurrencyEtb, KpiAggregationMethod.Sum, 2, 0m, null, null, null, null, "ሲሳይ", true, "SYSTEM");

        var kFin2 = KpiDefinition.Create("P19-KPI-FIN02", "Operating Cost-to-Budget Ratio (%)", oFin2.Id, ceoUnit.Id, OrgHierarchyLevel.CEO, "%", KpiPolarity.RangeTarget, InverseCalculationMode.Br033LinearInverse, CycleFrequency.Quarterly, 8m, 91m, 95m, "00000001", rangeMin: 90m, rangeMax: 98m).Value!;
        kFin2.ConfigureAdvancedMeasurement("የበጀት አጠቃቀም ምጣኔ (%)", KpiMeasurementType.RatioRate, KpiAggregationMethod.WeightedAverage, 2, 0m, 100m, null, null, null, "ሲሳይ", true, "SYSTEM");

        var kInt1 = KpiDefinition.Create("P19-KPI-INT01", "Core Service Delivery Cycle Time (Days)", oInt1.Id, ceoUnit.Id, OrgHierarchyLevel.CEO, "Days", KpiPolarity.LowerIsBetter, InverseCalculationMode.RatioInverse, CycleFrequency.Quarterly, 15m, 8m, 4m, "00000001").Value!;
        kInt1.ConfigureAdvancedMeasurement("ዋና ዋና አገልግሎቶች የሚፈጁት አማካይ ጊዜ (ቀናት)", KpiMeasurementType.DurationTime, KpiAggregationMethod.Average, 2, 0.5m, 30m, null, null, null, "ሸዋ", true, "SYSTEM");

        var kInt2 = KpiDefinition.Create("P19-KPI-INT02", "Procurement Requests Fulfilled On-Time (Count)", oInt2.Id, ceoUnit.Id, OrgHierarchyLevel.CEO, "Items", KpiPolarity.HigherIsBetter, InverseCalculationMode.RatioInverse, CycleFrequency.Quarterly, 15m, 180m, 260m, "00000001").Value!;
        kInt2.ConfigureAdvancedMeasurement("በወቅቱ የተፈጸሙ የግዥና አቅርቦት ጥያቄዎች (ቁጥር)", KpiMeasurementType.NumberCount, KpiAggregationMethod.Sum, 0, 0m, null, null, null, null, "ማንያዘሃል", true, "SYSTEM");

        var kInt3 = KpiDefinition.Create("P19-KPI-INT03", "Core Workflow Digital Audit Compliance (Binary)", oInt3.Id, ceoUnit.Id, OrgHierarchyLevel.CEO, "Yes/No", KpiPolarity.HigherIsBetter, InverseCalculationMode.RatioInverse, CycleFrequency.Quarterly, 10m, 0m, 1m, "00000001").Value!;
        kInt3.ConfigureAdvancedMeasurement("የዲጂታል አሰራርና የውስጥ ቁጥጥር ማረጋገጫ (አዎ/አይ)", KpiMeasurementType.BinaryYesNo, KpiAggregationMethod.Average, 0, 0m, 1m, null, null, null, "ሸዋ", true, "SYSTEM");

        var kLrn1 = KpiDefinition.Create("P19-KPI-LRN01", "Average Training Hours per Employee (Avg)", oLrn1.Id, ceoUnit.Id, OrgHierarchyLevel.CEO, "Hours", KpiPolarity.HigherIsBetter, InverseCalculationMode.RatioInverse, CycleFrequency.Quarterly, 12m, 24m, 48m, "00000001").Value!;
        kLrn1.ConfigureAdvancedMeasurement("በአንድ ሰራተኛ የተሰጠ አማካይ የስልጠና ሰዓት", KpiMeasurementType.AverageMean, KpiAggregationMethod.Average, 1, 0m, 160m, null, null, null, "ሽዋ ወይን", true, "SYSTEM");

        var kLrn2 = KpiDefinition.Create("P19-KPI-LRN02", "Leadership & Governance Readiness Index (Index)", oLrn2.Id, ceoUnit.Id, OrgHierarchyLevel.CEO, "Index", KpiPolarity.HigherIsBetter, InverseCalculationMode.RatioInverse, CycleFrequency.Quarterly, 8m, 70m, 90m, "00000001").Value!;
        kLrn2.ConfigureAdvancedMeasurement("የአመራርና የአፈጻጸም አስተዳደር ዝግጁነት መለኪያ (Index)", KpiMeasurementType.IndexScore, KpiAggregationMethod.WeightedAverage, 2, 0m, 100m, null, null, null, "አምባዬ", true, "SYSTEM");

        await db.KpiDefinitions.AddRangeAsync([kCus1, kCus2, kFin1, kFin2, kInt1, kInt2, kInt3, kLrn1, kLrn2], ct);
        await db.SaveChangesAsync(ct);

        var kIntInd = kInt1.CascadeToChild("P19-KPI-IND01", oIntInd.Id, teamUnit.Id, OrgHierarchyLevel.Individual, 3.5m, 40m, "00000022").Value!;
        kIntInd.ConfigureAdvancedMeasurement("የግለሰብ አገልግሎት ማጠናቀቂያ ጊዜ (ቀናት)", KpiMeasurementType.DurationTime, KpiAggregationMethod.Average, 2, 0.5m, 20m, null, null, null, "አምባዬ", true, "SYSTEM");
        await db.KpiDefinitions.AddAsync(kIntInd, ct);
        await db.SaveChangesAsync(ct);

        var qtList = new[]
        {
            KpiQuarterlyTarget.Create(kCus1.Id, "2019 EC", 78m, 82m, 86m, 89m, 92m, 86m, 92m, "ሁሉም", "SYSTEM").Value!,
            KpiQuarterlyTarget.Create(kCus2.Id, "2019 EC", 420m, 150m, 160m, 170m, 170m, 310m, 650m, "ሁሉም", "SYSTEM").Value!,
            KpiQuarterlyTarget.Create(kFin1.Id, "2019 EC", 120m, 35m, 40m, 42m, 43m, 75m, 160m, "ሲሳይ", "SYSTEM").Value!,
            KpiQuarterlyTarget.Create(kFin2.Id, "2019 EC", 91m, 92m, 94m, 95m, 95m, 94m, 95m, "ሲሳይ", "SYSTEM").Value!,
            KpiQuarterlyTarget.Create(kInt1.Id, "2019 EC", 8m, 6.5m, 5.5m, 4.5m, 4.0m, 5.5m, 4.0m, "ሸዋ", "SYSTEM").Value!,
            KpiQuarterlyTarget.Create(kInt2.Id, "2019 EC", 180m, 60m, 65m, 65m, 70m, 125m, 260m, "ማንያዘሃል", "SYSTEM").Value!,
            KpiQuarterlyTarget.Create(kInt3.Id, "2019 EC", 0m, 1m, 1m, 1m, 1m, 1m, 1m, "ሸዋ", "SYSTEM").Value!,
            KpiQuarterlyTarget.Create(kLrn1.Id, "2019 EC", 24m, 10m, 12m, 13m, 13m, 22m, 48m, "ሽዋ ወይን", "SYSTEM").Value!,
            KpiQuarterlyTarget.Create(kLrn2.Id, "2019 EC", 70m, 75m, 80m, 85m, 90m, 80m, 90m, "አምባዬ", "SYSTEM").Value!,
            KpiQuarterlyTarget.Create(kIntInd.Id, "2019 EC", 6m, 5.0m, 4.2m, 3.8m, 3.5m, 4.2m, 3.5m, "አምባዬ", "SYSTEM").Value!
        };
        qtList[0].RecordQuarterActual(1, 84.5m, 845m, 1000m, "SYSTEM");
        qtList[1].RecordQuarterActual(1, 158m, null, null, "SYSTEM");
        qtList[2].RecordQuarterActual(1, 36.2m, null, null, "SYSTEM");
        qtList[3].RecordQuarterActual(1, 93.1m, null, null, "SYSTEM");
        qtList[4].RecordQuarterActual(1, 6.0m, null, null, "SYSTEM");
        qtList[5].RecordQuarterActual(1, 63m, null, null, "SYSTEM");
        qtList[6].RecordQuarterActual(1, 1m, null, null, "SYSTEM");
        qtList[7].RecordQuarterActual(1, 11.5m, null, null, "SYSTEM");
        qtList[8].RecordQuarterActual(1, 77m, null, null, "SYSTEM");
        await db.KpiQuarterlyTargets.AddRangeAsync(qtList, ct);
    }
}
