using System.Text.Json;
using BSC.Application.Abstractions;
using BSC.Domain.Analytics;
using BSC.Application.Platform;
using BSC.Domain.Common;
using BSC.Domain.Configuration;
using BSC.Domain.ContinuousReview;
using BSC.Domain.Evaluation;
using BSC.Domain.Governance;
using BSC.Domain.Organization;
using BSC.Domain.Pip;
using BSC.Domain.Scorecard;
using BSC.Infrastructure.Persistence.Configurations;
using MediatR;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace BSC.Infrastructure.Persistence;

public sealed class ApplicationUser : IdentityUser
{
    public string EmployeeId { get; set; } = "00000000";
    public long? OrgUnitId { get; set; }
    public long? TenantId { get; set; }
    public string CostCenter { get; set; } = "CORP";
    public string FullName { get; set; } = string.Empty;
}

public sealed class ApplicationRole : IdentityRole
{
    public string? Description { get; set; }
}

public sealed class BscDbContext(DbContextOptions<BscDbContext> options, ITenantContext tenantContext)
    : IdentityDbContext<ApplicationUser, ApplicationRole, string>(options), IUnitOfWork
{
    private readonly ITenantContext _tenantContext = tenantContext;
    public DbSet<OrgUnit> OrgUnits => Set<OrgUnit>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<ActingDelegationWindow> ActingDelegations => Set<ActingDelegationWindow>();

    public DbSet<ReportingPeriod> ReportingPeriods => Set<ReportingPeriod>();
    public DbSet<RatingScaleBand> RatingScaleBands => Set<RatingScaleBand>();
    public DbSet<WindowGate> WindowGates => Set<WindowGate>();
    public DbSet<StandardObjectiveCatalog> StandardObjectives => Set<StandardObjectiveCatalog>();
    public DbSet<StandardKpiCatalog> StandardKpis => Set<StandardKpiCatalog>();
    public DbSet<MeasurementUnitCatalog> MeasurementUnits => Set<MeasurementUnitCatalog>();
    public DbSet<CurrencyCatalog> Currencies => Set<CurrencyCatalog>();
    public DbSet<EnterpriseSystemSettings> EnterpriseSystemSettings => Set<EnterpriseSystemSettings>();
    public DbSet<EthiopianHolidayConfig> EthiopianHolidays => Set<EthiopianHolidayConfig>();
    public DbSet<UserCalendarPreference> UserCalendarPreferences => Set<UserCalendarPreference>();

    public DbSet<StrategyMap> StrategyMaps => Set<StrategyMap>();
    public DbSet<PerspectiveWeightConfig> PerspectiveWeights => Set<PerspectiveWeightConfig>();
    public DbSet<PlanningCycle> PlanningCycles => Set<PlanningCycle>();
    public DbSet<PlanVersionSnapshot> PlanVersionSnapshots => Set<PlanVersionSnapshot>();
    public DbSet<PlanImportBatch> PlanImportBatches => Set<PlanImportBatch>();
    public DbSet<PlanImportRowLog> PlanImportRowLogs => Set<PlanImportRowLog>();
    public DbSet<StrategicTheme> StrategicThemes => Set<StrategicTheme>();
    public DbSet<StrategicObjective> StrategicObjectives => Set<StrategicObjective>();
    public DbSet<StrategyMapCauseLink> StrategyMapCauseLinks => Set<StrategyMapCauseLink>();
    public DbSet<ObjectiveCascadeLink> ObjectiveCascadeLinks => Set<ObjectiveCascadeLink>();
    public DbSet<ScorecardRoot> Scorecards => Set<ScorecardRoot>();
    public DbSet<KpiInitiative> Initiatives => Set<KpiInitiative>();
    public DbSet<ActionPlanItem> ActionPlanItems => Set<ActionPlanItem>();
    public DbSet<RiskIssue> RisksAndIssues => Set<RiskIssue>();

    public DbSet<KpiDefinition> KpiDefinitions => Set<KpiDefinition>();
    public DbSet<KpiQuarterlyTarget> KpiQuarterlyTargets => Set<KpiQuarterlyTarget>();
    public DbSet<KpiDefinitionVersion> KpiDefinitionVersions => Set<KpiDefinitionVersion>();
    public DbSet<KpiPerformanceRecord> KpiPerformanceRecords => Set<KpiPerformanceRecord>();
    public DbSet<EvidenceDocument> EvidenceDocuments => Set<EvidenceDocument>();

    public DbSet<EpdmsRecord> EpdmsRecords => Set<EpdmsRecord>();
    public DbSet<PerformanceEvaluation> PerformanceEvaluations => Set<PerformanceEvaluation>();
    public DbSet<EmployeeBscEligibility> EmployeeBscEligibilities => Set<EmployeeBscEligibility>();
    public DbSet<PipPlan> PipPlans => Set<PipPlan>();
    public DbSet<PipProgressReview> PipProgressReviews => Set<PipProgressReview>();
    public DbSet<Feedback360Cycle> Feedback360Cycles => Set<Feedback360Cycle>();
    public DbSet<Feedback360Invitation> Feedback360Invitations => Set<Feedback360Invitation>();

    public DbSet<AuditLogEntry> AuditLogs => Set<AuditLogEntry>();
    public DbSet<NotificationMessage> Notifications => Set<NotificationMessage>();

    public DbSet<ReportTemplate> ReportTemplates => Set<ReportTemplate>();
    public DbSet<ScheduledReportSubscription> ScheduledReports => Set<ScheduledReportSubscription>();

    // --- Enterprise enhancement modules -------------------------------------
    public DbSet<BranchRegion> BranchRegions => Set<BranchRegion>();
    public DbSet<BranchZone> BranchZones => Set<BranchZone>();
    public DbSet<Branch> Branches => Set<Branch>();

    public DbSet<ApprovalMatrixRule> ApprovalMatrixRules => Set<ApprovalMatrixRule>();
    public DbSet<ApprovalRequest> ApprovalRequests => Set<ApprovalRequest>();
    public DbSet<ApprovalTask> ApprovalTasks => Set<ApprovalTask>();
    public DbSet<ApprovalHistoryEntry> ApprovalHistory => Set<ApprovalHistoryEntry>();

    public DbSet<EvidenceDocumentVersion> EvidenceDocumentVersions => Set<EvidenceDocumentVersion>();
    public DbSet<DocumentRetentionPolicy> DocumentRetentionPolicies => Set<DocumentRetentionPolicy>();
    public DbSet<EvidenceAccessLog> EvidenceAccessLogs => Set<EvidenceAccessLog>();
    public DbSet<SegregationOfDutiesRule> SoDRules => Set<SegregationOfDutiesRule>();
    public DbSet<UserAccessReviewRecord> AccessReviews => Set<UserAccessReviewRecord>();

    public DbSet<NotificationPreference> NotificationPreferences => Set<NotificationPreference>();
    public DbSet<NotificationTemplate> NotificationTemplates => Set<NotificationTemplate>();
    public DbSet<DiscussionThread> DiscussionThreads => Set<DiscussionThread>();
    public DbSet<DiscussionComment> DiscussionComments => Set<DiscussionComment>();

    public DbSet<EmployeeCheckIn> EmployeeCheckIns => Set<EmployeeCheckIn>();
    public DbSet<CheckInFollowUp> CheckInFollowUps => Set<CheckInFollowUp>();
    public DbSet<CompetencyCatalogItem> Competencies => Set<CompetencyCatalogItem>();
    public DbSet<CompetencyRating> CompetencyRatings => Set<CompetencyRating>();
    public DbSet<IndividualDevelopmentPlan> IndividualDevelopmentPlans => Set<IndividualDevelopmentPlan>();
    public DbSet<RecognitionAward> RecognitionAwards => Set<RecognitionAward>();
    public DbSet<CalibrationSession> CalibrationSessions => Set<CalibrationSession>();
    public DbSet<CalibrationAdjustment> CalibrationAdjustments => Set<CalibrationAdjustment>();

    public DbSet<IntegrationOutboxMessage> IntegrationOutbox => Set<IntegrationOutboxMessage>();
    public DbSet<FeatureFlag> FeatureFlags => Set<FeatureFlag>();
    public DbSet<SystemApiClient> SystemApiClients => Set<SystemApiClient>();
    public DbSet<HrisEmployeeSnapshot> HrisSnapshots => Set<HrisEmployeeSnapshot>();
    public DbSet<Tenant> Tenants => Set<Tenant>();
    public DbSet<CompetencyLevelDefinition> CompetencyLevels => Set<CompetencyLevelDefinition>();
    public DbSet<RoleCompetencyProfile> RoleCompetencyProfiles => Set<RoleCompetencyProfile>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.Entity<OrgUnit>(e =>
        {
            e.ToTable("OrgUnits", "org");
            e.HasIndex(x => x.Code).IsUnique();
            e.HasIndex(x => new { x.ParentId, x.HierarchyLevel });
            e.Property(x => x.OrgUnitType).HasMaxLength(64);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<Employee>(e =>
        {
            e.ToTable("Employees", "org");
            e.HasIndex(x => x.EmployeeId).IsUnique();
            e.Property(x => x.EmployeeId).HasMaxLength(8).IsRequired();
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<ActingDelegationWindow>(e =>
        {
            e.ToTable("ActingDelegations", "org");
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<ReportingPeriod>(e =>
        {
            e.ToTable("ReportingPeriods", "cfg");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<RatingScaleBand>(e =>
        {
            e.ToTable("RatingScaleBands", "cfg");
            e.Property(x => x.MinPercentInclusive).HasPrecision(6, 2);
            e.Property(x => x.MaxPercentInclusive).HasPrecision(6, 2);
        });

        builder.Entity<WindowGate>(e =>
        {
            e.ToTable("WindowGates", "cfg");
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<StrategyMap>(e =>
        {
            e.ToTable("StrategyMaps", "bsc");
            e.HasIndex(x => x.MapCode).IsUnique();
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasMany(x => x.Themes).WithOne().HasForeignKey(t => t.StrategyMapId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Objectives).WithOne().HasForeignKey(o => o.StrategyMapId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.CauseEffectLinks).WithOne().HasForeignKey(c => c.StrategyMapId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(x => x.Themes).UsePropertyAccessMode(PropertyAccessMode.Field);
            e.Navigation(x => x.Objectives).UsePropertyAccessMode(PropertyAccessMode.Field);
            e.Navigation(x => x.CauseEffectLinks).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        builder.Entity<StrategicTheme>(e => e.ToTable("StrategicThemes", "bsc"));
        builder.Entity<StrategicObjective>(e =>
        {
            e.ToTable("StrategicObjectives", "bsc");
            e.HasIndex(x => new { x.OrgUnitId, x.HierarchyLevel, x.Perspective });
            e.Property(x => x.WeightPercent).HasPrecision(6, 2);
            e.Property(x => x.TargetScore).HasPrecision(6, 2);
            e.Property(x => x.ReviewedBy).HasMaxLength(8);
            e.Property(x => x.ReviewerComments).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasMany(x => x.Initiatives).WithOne().HasForeignKey(i => i.ObjectiveId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Risks).WithOne().HasForeignKey(r => r.ObjectiveId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.ChildLinks).WithOne().HasForeignKey(l => l.ParentObjectiveId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.ParentLinks).WithOne().HasForeignKey(l => l.ChildObjectiveId).OnDelete(DeleteBehavior.Restrict);
            e.Navigation(x => x.Initiatives).UsePropertyAccessMode(PropertyAccessMode.Field);
            e.Navigation(x => x.Risks).UsePropertyAccessMode(PropertyAccessMode.Field);
            e.Navigation(x => x.ChildLinks).UsePropertyAccessMode(PropertyAccessMode.Field);
            e.Navigation(x => x.ParentLinks).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        builder.Entity<StrategyMapCauseLink>(e =>
        {
            e.ToTable("StrategyMapCauseLinks", "bsc");
            e.HasIndex(x => new { x.StrategyMapId, x.FromObjectiveId, x.ToObjectiveId }).IsUnique();
            e.Property(x => x.HypothesisNote).HasMaxLength(500);
        });

        builder.Entity<ObjectiveCascadeLink>(e =>
        {
            e.ToTable("ObjectiveCascadeLinks", "bsc");
            e.HasIndex(x => new { x.ParentObjectiveId, x.ChildObjectiveId }).IsUnique();
            e.HasIndex(x => new { x.Perspective, x.ApprovalStatus });
            e.Property(x => x.ContributionWeightPercent).HasPrecision(6, 2);
            e.Property(x => x.AlignmentNotes).HasMaxLength(500);
            e.Property(x => x.ReviewerComments).HasMaxLength(500);
            e.Property(x => x.ApprovedBy).HasMaxLength(8);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<ScorecardRoot>(e =>
        {
            e.ToTable("Scorecards", "bsc");
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<KpiInitiative>(e =>
        {
            e.ToTable("Initiatives", "bsc");
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.BudgetAmount).HasPrecision(18, 2);
            e.Property(x => x.ProgressPercent).HasPrecision(5, 2);
            e.Property(x => x.ReviewedBy).HasMaxLength(8);
            e.Property(x => x.ReviewerComments).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasMany(x => x.ActionPlans).WithOne().HasForeignKey(a => a.InitiativeId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(x => x.ActionPlans).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        builder.Entity<ActionPlanItem>(e =>
        {
            e.ToTable("ActionPlanItems", "bsc");
            e.Property(x => x.Title).HasMaxLength(250);
            e.Property(x => x.AssigneeEmployeeId).HasMaxLength(8);
            e.Property(x => x.DeliverableNotes).HasMaxLength(1000);
        });

        builder.Entity<RiskIssue>(e =>
        {
            e.ToTable("RisksAndIssues", "bsc");
            e.Property(x => x.CorrectiveAction).HasMaxLength(1000);
            e.Property(x => x.MitigationPlan).HasMaxLength(1000);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<KpiDefinition>(e =>
        {
            e.ToTable("KpiDefinitions", "kpi");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.WeightPercent).HasPrecision(6, 2);
            e.Property(x => x.BaselineValue).HasPrecision(18, 4);
            e.Property(x => x.AnnualTargetValue).HasPrecision(18, 4);
            e.Property(x => x.RangeMinValue).HasPrecision(18, 4);
            e.Property(x => x.RangeMaxValue).HasPrecision(18, 4);
            e.Property(x => x.MinAllowableValue).HasPrecision(18, 4);
            e.Property(x => x.MaxAllowableValue).HasPrecision(18, 4);
            e.Property(x => x.NameAm).HasMaxLength(350);
            e.Property(x => x.FormulaExpression).HasMaxLength(300);
            e.Property(x => x.NumeratorLabel).HasMaxLength(200);
            e.Property(x => x.DenominatorLabel).HasMaxLength(200);
            e.Property(x => x.ResponsibleOwnerName).HasMaxLength(150);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.Navigation(x => x.PerformanceRecords)
                .HasField("_records")
                .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        builder.Entity<KpiPerformanceRecord>(e =>
        {
            e.ToTable("KpiPerformanceRecords", "kpi");
            e.HasIndex(x => new { x.KpiDefinitionId, x.ReportingPeriodId }).IsUnique();
            e.Property(x => x.BaselineValue).HasPrecision(18, 4);
            e.Property(x => x.TargetValue).HasPrecision(18, 4);
            e.Property(x => x.ActualValue).HasPrecision(18, 4);
            e.Property(x => x.NumeratorActual).HasPrecision(18, 4);
            e.Property(x => x.DenominatorActual).HasPrecision(18, 4);
            e.Property(x => x.AchievementPercent).HasPrecision(7, 2);
            e.Property(x => x.WeightedScore).HasPrecision(7, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<EvidenceDocument>(e =>
        {
            e.ToTable("EvidenceDocuments", "kpi");
            e.Property(x => x.FileName).HasMaxLength(255);
            e.Property(x => x.ContentType).HasMaxLength(120);
            e.Property(x => x.StoragePath).HasMaxLength(500);
            e.Property(x => x.UploadedBy).HasMaxLength(8);
            e.HasOne<KpiPerformanceRecord>().WithMany().HasForeignKey(x => x.KpiPerformanceRecordId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<PerformanceEvaluation>(e =>
        {
            e.ToTable("PerformanceEvaluations", "evl");
            e.Property(x => x.KpiCompositePercent).HasPrecision(7, 2);
            e.Property(x => x.CompetencyScoreOutOf5).HasPrecision(4, 2);
            e.Property(x => x.FinalScoreOutOf5).HasPrecision(4, 2);
            e.Property(x => x.ProratedWeightFactor).HasPrecision(5, 4);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.ApplyConfiguration(new EmployeeBscEligibilityConfiguration());
        builder.ApplyConfiguration(new PerspectiveWeightConfigConfiguration());
        builder.ApplyConfiguration(new PlanningCycleConfiguration());
        builder.ApplyConfiguration(new PlanVersionSnapshotConfiguration());
        builder.ApplyConfiguration(new KpiQuarterlyTargetConfiguration());
        builder.ApplyConfiguration(new KpiDefinitionVersionConfiguration());
        builder.ApplyConfiguration(new PlanImportBatchConfiguration());
        builder.ApplyConfiguration(new PlanImportRowLogConfiguration());

        builder.Entity<EpdmsRecord>(e =>
        {
            e.ToTable("EpdmsRecords", "evl");
            e.Property(x => x.PlannedValue).HasPrecision(18, 4);
            e.Property(x => x.ActualValue).HasPrecision(18, 4);
            e.Property(x => x.AchievementPercent).HasPrecision(7, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<PipPlan>(e =>
        {
            e.ToTable("PipPlans", "evl");
            e.Property(x => x.TargetAchievementThresholdPercent).HasPrecision(6, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<PipProgressReview>(e =>
        {
            e.ToTable("PipProgressReviews", "evl");
            e.Property(x => x.AchievedPercent).HasPrecision(7, 2);
        });

        builder.Entity<StandardObjectiveCatalog>(e => e.ToTable("StandardObjectives", "cfg"));
        builder.Entity<StandardKpiCatalog>(e => e.ToTable("StandardKpis", "cfg"));
        builder.Entity<MeasurementUnitCatalog>(e => e.ToTable("MeasurementUnits", "cfg"));
        builder.Entity<CurrencyCatalog>(e => e.ToTable("Currencies", "cfg"));

        builder.Entity<EnterpriseSystemSettings>(e =>
        {
            e.ToTable("EnterpriseSystemSettings", "cfg");
            e.Property(x => x.OrganizationNameAm).HasMaxLength(200).IsRequired();
            e.Property(x => x.OrganizationNameEn).HasMaxLength(200).IsRequired();
            e.Property(x => x.ThemeKey).HasMaxLength(64).IsRequired();
            e.Property(x => x.ExcellentMinPercent).HasPrecision(6, 2);
            e.Property(x => x.GoodMinPercent).HasPrecision(6, 2);
            e.Property(x => x.SatisfactoryMinPercent).HasPrecision(6, 2);
            e.Property(x => x.NeedsImprovementMinPercent).HasPrecision(6, 2);
            e.Property(x => x.MaxClampPercent).HasPrecision(6, 2);
            e.Property(x => x.EscalationThresholdPercent).HasPrecision(6, 2);
            e.Property(x => x.ActivePlanYearLabel).HasMaxLength(80).IsRequired();
            e.Property(x => x.NumberFormatLocale).HasMaxLength(24).IsRequired();
            e.Property(x => x.DefaultDashboardLens).HasMaxLength(48).IsRequired();
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<EthiopianHolidayConfig>(e =>
        {
            e.ToTable("EthiopianHolidays", "cfg");
            e.HasIndex(x => new { x.EthMonth, x.EthDay });
            e.Property(x => x.NameAm).HasMaxLength(200).IsRequired();
            e.Property(x => x.NameEn).HasMaxLength(200).IsRequired();
            e.Property(x => x.Notes).HasMaxLength(400);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<UserCalendarPreference>(e =>
        {
            e.ToTable("UserCalendarPreferences", "cfg");
            e.HasIndex(x => x.EmployeeId).IsUnique();
            e.Property(x => x.EmployeeId).HasMaxLength(8).IsRequired();
        });

        builder.Entity<Feedback360Cycle>(e =>
        {
            e.ToTable("Feedback360Cycles", "fbk");
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<Feedback360Invitation>(e =>
        {
            e.ToTable("Feedback360Invitations", "fbk");
            e.Property(x => x.OverallScore).HasPrecision(4, 2);
        });

        builder.Entity<AuditLogEntry>(e =>
        {
            e.ToTable("AuditLogs", "aud");
            e.HasIndex(x => new { x.EntityName, x.OccurredAtUtc });
            e.HasIndex(x => new { x.ActorId, x.OccurredAtUtc });
            e.HasIndex(x => x.OccurredAtUtc);
            e.Property(x => x.ActorId).HasMaxLength(64);
            e.Property(x => x.UserName).HasMaxLength(200);
            e.Property(x => x.EntityName).HasMaxLength(120);
            e.Property(x => x.EntityKey).HasMaxLength(120);
            e.Property(x => x.ActionType).HasMaxLength(64);
            e.Property(x => x.Source).HasMaxLength(32);
            e.Property(x => x.HttpMethod).HasMaxLength(16);
            e.Property(x => x.RequestPath).HasMaxLength(500);
            e.Property(x => x.Module).HasMaxLength(100);
            e.Property(x => x.Summary).HasMaxLength(1000);
            e.Property(x => x.ClientIp).HasMaxLength(64);
        });

        builder.Entity<NotificationMessage>(e =>
        {
            e.ToTable("Notifications", "aud");
            e.HasIndex(x => new { x.RecipientEmployeeId, x.IsRead, x.CreatedAtUtc });
        });

        builder.Entity<ReportTemplate>(e =>
        {
            e.ToTable("ReportTemplates", "rpt");
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.GroupByField).HasMaxLength(64);
            e.Property(x => x.AggregationMode).HasMaxLength(64);
            e.Property(x => x.OwnerEmployeeId).HasMaxLength(8);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<ScheduledReportSubscription>(e =>
        {
            e.ToTable("ScheduledReports", "rpt");
            e.Property(x => x.CronExpression).HasMaxLength(64);
            e.Property(x => x.RecipientEmailsCsv).HasMaxLength(1000);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasOne<ReportTemplate>().WithMany().HasForeignKey(x => x.ReportTemplateId).OnDelete(DeleteBehavior.Cascade);
        });

        ConfigureEnterpriseModules(builder);
    }

    private void ConfigureEnterpriseModules(ModelBuilder builder)
    {
        builder.Entity<BranchRegion>(e =>
        {
            e.ToTable("BranchRegions", "org");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(32);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<BranchZone>(e =>
        {
            e.ToTable("BranchZones", "org");
            e.HasIndex(x => new { x.RegionId, x.Code }).IsUnique();
            e.Property(x => x.Code).HasMaxLength(32);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<Branch>(e =>
        {
            e.ToTable("Branches", "org");
            e.HasIndex(x => x.BranchCode).IsUnique();
            e.HasIndex(x => new { x.ZoneId, x.BranchStatus });
            e.Property(x => x.BranchCode).HasMaxLength(24);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.City).HasMaxLength(120);
            e.Property(x => x.PhysicalAddress).HasMaxLength(400);
            e.Property(x => x.Latitude).HasPrecision(9, 6);
            e.Property(x => x.Longitude).HasPrecision(9, 6);
            e.Property(x => x.ContactPhone).HasMaxLength(40);
            e.Property(x => x.ContactEmail).HasMaxLength(200);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<ApprovalMatrixRule>(e =>
        {
            e.ToTable("ApprovalMatrixRules", "aud");
            e.Property(x => x.RuleName).HasMaxLength(120);
            e.Property(x => x.ApproverRoleCsv).HasMaxLength(400);
            e.Property(x => x.ApproverEmployeeCsv).HasMaxLength(400);
            e.Property(x => x.EscalationRoleName).HasMaxLength(100);
            e.Property(x => x.MinWeightPercent).HasPrecision(6, 2);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<ApprovalRequest>(e =>
        {
            e.ToTable("ApprovalRequests", "aud");
            e.HasIndex(x => new { x.SubjectType, x.SubjectEntityId, x.Status });
            e.HasIndex(x => new { x.Status, x.LevelDueAtUtc });
            e.Property(x => x.SubjectLabel).HasMaxLength(250);
            e.Property(x => x.SubmittedBy).HasMaxLength(64);
            e.Property(x => x.RequestedPermissionKey).HasMaxLength(120);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasMany(x => x.Tasks).WithOne().HasForeignKey(t => t.ApprovalRequestId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(x => x.Tasks).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        builder.Entity<ApprovalTask>(e =>
        {
            e.ToTable("ApprovalTasks", "aud");
            e.HasIndex(x => new { x.ApprovalRequestId, x.Level });
            e.HasIndex(x => new { x.AssigneeEmployeeId, x.Status });
            e.Property(x => x.AssigneeRoleName).HasMaxLength(100);
            e.Property(x => x.AssigneeEmployeeId).HasMaxLength(8);
            e.Property(x => x.Comments).HasMaxLength(1000);
            e.Property(x => x.AttachmentPath).HasMaxLength(500);
        });

        builder.Entity<ApprovalHistoryEntry>(e =>
        {
            e.ToTable("ApprovalHistory", "aud");
            e.HasIndex(x => new { x.ApprovalRequestId, x.Sequence }).IsUnique();
            e.Property(x => x.ActorId).HasMaxLength(64);
            e.Property(x => x.Action).HasMaxLength(64);
            e.Property(x => x.PayloadSha256).HasMaxLength(64);
            e.Property(x => x.PreviousEntrySha256).HasMaxLength(64);
            e.Property(x => x.Comments).HasMaxLength(1000);
            e.Property(x => x.AttachmentPath).HasMaxLength(500);
        });

        builder.Entity<EvidenceDocument>(e =>
        {
            e.Property(x => x.ChecksumSha256).HasMaxLength(64);
            e.Property(x => x.CheckedOutByEmployeeId).HasMaxLength(8);
            e.Property(x => x.DocumentCategory).HasMaxLength(64);
            e.HasIndex(x => new { x.DocumentStatus, x.DisposeAfterUtc });
        });

        builder.Entity<EvidenceDocumentVersion>(e =>
        {
            e.ToTable("EvidenceDocumentVersions", "kpi");
            e.HasIndex(x => new { x.EvidenceDocumentId, x.VersionNumber }).IsUnique();
            e.Property(x => x.FileName).HasMaxLength(255);
            e.Property(x => x.ContentType).HasMaxLength(120);
            e.Property(x => x.StoragePath).HasMaxLength(500);
            e.Property(x => x.ChecksumSha256).HasMaxLength(64);
            e.Property(x => x.ChangeNote).HasMaxLength(500);
            e.HasOne<EvidenceDocument>().WithMany().HasForeignKey(v => v.EvidenceDocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DocumentRetentionPolicy>(e =>
        {
            e.ToTable("DocumentRetentionPolicies", "kpi");
            e.Property(x => x.PolicyName).HasMaxLength(120);
            e.Property(x => x.AppliesToCategory).HasMaxLength(64);
            e.Property(x => x.DisposalAction).HasMaxLength(20);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<EvidenceAccessLog>(e =>
        {
            e.ToTable("EvidenceAccessLogs", "kpi");
            e.HasIndex(x => new { x.EvidenceDocumentId, x.OccurredAtUtc });
            e.Property(x => x.ActorId).HasMaxLength(64);
            e.Property(x => x.Reason).HasMaxLength(300);
            e.Property(x => x.ClientIp).HasMaxLength(64);
            e.HasOne<EvidenceDocument>().WithMany().HasForeignKey(l => l.EvidenceDocumentId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<SegregationOfDutiesRule>(e =>
        {
            e.ToTable("SoDRules", "cfg");
            e.Property(x => x.PermissionKeyA).HasMaxLength(120);
            e.Property(x => x.PermissionKeyB).HasMaxLength(120);
            e.Property(x => x.Description).HasMaxLength(400);
        });

        builder.Entity<UserAccessReviewRecord>(e =>
        {
            e.ToTable("AccessReviews", "aud");
            e.HasIndex(x => new { x.ReviewCampaign, x.SubjectUserId });
            e.Property(x => x.ReviewCampaign).HasMaxLength(120);
            e.Property(x => x.SubjectUserId).HasMaxLength(64);
            e.Property(x => x.SubjectUserName).HasMaxLength(200);
            e.Property(x => x.ScopeSummary).HasMaxLength(300);
            e.Property(x => x.RolesCsv).HasMaxLength(1000);
            e.Property(x => x.Justification).HasMaxLength(1000);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<NotificationPreference>(e =>
        {
            e.ToTable("NotificationPreferences", "aud");
            e.HasIndex(x => new { x.EmployeeId, x.Category }).IsUnique();
            e.Property(x => x.EmployeeId).HasMaxLength(8).IsRequired();
            e.Property(x => x.Category).HasMaxLength(64).IsRequired();
        });

        builder.Entity<NotificationTemplate>(e =>
        {
            e.ToTable("NotificationTemplates", "aud");
            e.HasIndex(x => new { x.TemplateKey, x.Language, x.Channel }).IsUnique();
            e.Property(x => x.TemplateKey).HasMaxLength(80);
            e.Property(x => x.Language).HasMaxLength(2);
            e.Property(x => x.Subject).HasMaxLength(200);
            e.Property(x => x.Body).HasMaxLength(4000);
        });

        builder.Entity<DiscussionThread>(e =>
        {
            e.ToTable("DiscussionThreads", "aud");
            e.HasIndex(x => new { x.SubjectType, x.SubjectEntityId }).IsUnique();
            e.Property(x => x.SubjectType).HasMaxLength(120);
            e.Property(x => x.Title).HasMaxLength(300);
            e.Property(x => x.CreatedByEmployeeId).HasMaxLength(8);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasMany(x => x.Comments).WithOne().HasForeignKey(c => c.DiscussionThreadId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(x => x.Comments).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        builder.Entity<DiscussionComment>(e =>
        {
            e.ToTable("DiscussionComments", "aud");
            e.Property(x => x.AuthorEmployeeId).HasMaxLength(8);
            e.Property(x => x.Body).HasMaxLength(4000);
            e.Property(x => x.MentionsCsv).HasMaxLength(500);
        });

        builder.Entity<EmployeeCheckIn>(e =>
        {
            e.ToTable("EmployeeCheckIns", "evl");
            e.HasIndex(x => new { x.EmployeeId, x.CheckInDate });
            e.Property(x => x.EmployeeId).HasMaxLength(8);
            e.Property(x => x.ManagerEmployeeId).HasMaxLength(8);
            e.Property(x => x.PeriodLabel).HasMaxLength(60);
            e.Property(x => x.WinsSummary).HasMaxLength(1000);
            e.Property(x => x.ChallengesSummary).HasMaxLength(1000);
            e.Property(x => x.SupportNeeded).HasMaxLength(1000);
            e.Property(x => x.ManagerResponse).HasMaxLength(2000);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasMany(x => x.FollowUps).WithOne().HasForeignKey(f => f.CheckInId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(x => x.FollowUps).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        builder.Entity<CheckInFollowUp>(e =>
        {
            e.ToTable("CheckInFollowUps", "evl");
            e.Property(x => x.OwnerEmployeeId).HasMaxLength(8);
            e.Property(x => x.Action).HasMaxLength(500);
        });

        builder.Entity<CompetencyCatalogItem>(e =>
        {
            e.ToTable("Competencies", "cfg");
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(24);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.NameAm).HasMaxLength(200);
            e.Property(x => x.Cluster).HasMaxLength(80);
            e.Property(x => x.Description).HasMaxLength(1000);
            e.Property(x => x.ProficiencyScale).HasMaxLength(20);
        });

        builder.Entity<CompetencyRating>(e =>
        {
            e.ToTable("CompetencyRatings", "evl");
            e.HasIndex(x => new { x.EmployeeId, x.ReportingPeriodId, x.CompetencyCatalogItemId }).IsUnique();
            e.Property(x => x.EmployeeId).HasMaxLength(8);
            e.Property(x => x.RatingOutOf5).HasPrecision(4, 2);
            e.Property(x => x.Comments).HasMaxLength(500);
        });

        builder.Entity<IndividualDevelopmentPlan>(e =>
        {
            e.ToTable("IndividualDevelopmentPlans", "evl");
            e.HasIndex(x => new { x.EmployeeId, x.FiscalYearLabel });
            e.Property(x => x.EmployeeId).HasMaxLength(8);
            e.Property(x => x.ManagerEmployeeId).HasMaxLength(8);
            e.Property(x => x.MentorEmployeeId).HasMaxLength(8);
            e.Property(x => x.FiscalYearLabel).HasMaxLength(80);
            e.Property(x => x.DevelopmentGoal).HasMaxLength(500);
            e.Property(x => x.PlannedActions).HasMaxLength(2000);
            e.Property(x => x.ProgressPercent).HasPrecision(5, 2);
            e.Property(x => x.ProgressNotes).HasMaxLength(1000);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<RecognitionAward>(e =>
        {
            e.ToTable("RecognitionAwards", "evl");
            e.HasIndex(x => x.EmployeeId);
            e.Property(x => x.EmployeeId).HasMaxLength(8);
            e.Property(x => x.AwardedByEmployeeId).HasMaxLength(8);
            e.Property(x => x.Citation).HasMaxLength(500);
        });

        builder.Entity<CalibrationSession>(e =>
        {
            e.ToTable("CalibrationSessions", "evl");
            e.Property(x => x.SessionName).HasMaxLength(150);
            e.Property(x => x.FacilitatorEmployeeId).HasMaxLength(8);
            e.Property(x => x.Notes).HasMaxLength(1000);
            e.Property(x => x.RowVersion).IsRowVersion();
            e.HasMany(x => x.Adjustments).WithOne().HasForeignKey(a => a.CalibrationSessionId).OnDelete(DeleteBehavior.Cascade);
            e.Navigation(x => x.Adjustments).UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        builder.Entity<CalibrationAdjustment>(e =>
        {
            e.ToTable("CalibrationAdjustments", "evl");
            e.HasIndex(x => new { x.CalibrationSessionId, x.EvaluationId }).IsUnique();
            e.Property(x => x.OriginalFinalScoreOutOf5).HasPrecision(4, 2);
            e.Property(x => x.AdjustedFinalScoreOutOf5).HasPrecision(4, 2);
            e.Property(x => x.Justification).HasMaxLength(1000);
        });

        builder.Entity<IntegrationOutboxMessage>(e =>
        {
            e.ToTable("IntegrationOutbox", "aud");
            e.HasIndex(x => new { x.ProcessedAtUtc, x.OccurredAtUtc });
            e.Property(x => x.EventType).HasMaxLength(200);
            e.Property(x => x.PayloadJson).HasMaxLength(8000);
            e.Property(x => x.CorrelationId).HasMaxLength(64);
            e.Property(x => x.LastError).HasMaxLength(2000);
        });

        builder.Entity<FeatureFlag>(e =>
        {
            e.ToTable("FeatureFlags", "cfg");
            e.HasIndex(x => x.FeatureKey).IsUnique();
            e.Property(x => x.FeatureKey).HasMaxLength(100);
            e.Property(x => x.Description).HasMaxLength(400);
            e.Property(x => x.AllowedRolesCsv).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<SystemApiClient>(e =>
        {
            e.ToTable("SystemApiClients", "cfg");
            e.HasIndex(x => x.ApiKeySha256).IsUnique();
            e.Property(x => x.ClientName).HasMaxLength(150);
            e.Property(x => x.ApiKeyPrefix).HasMaxLength(8);
            e.Property(x => x.ApiKeySha256).HasMaxLength(64);
            e.Property(x => x.ScopesCsv).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<CompetencyLevelDefinition>(e =>
        {
            e.ToTable("CompetencyLevels", "cfg");
            e.HasIndex(x => new { x.CompetencyCatalogItemId, x.LevelNumber }).IsUnique();
            e.Property(x => x.LevelName).HasMaxLength(60);
            e.Property(x => x.Descriptor).HasMaxLength(500);
            e.HasOne<CompetencyCatalogItem>().WithMany().HasForeignKey(x => x.CompetencyCatalogItemId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<RoleCompetencyProfile>(e =>
        {
            e.ToTable("RoleCompetencyProfiles", "cfg");
            e.HasIndex(x => new { x.RoleName, x.CompetencyCatalogItemId }).IsUnique();
            e.Property(x => x.RoleName).HasMaxLength(80);
            e.Property(x => x.RequiredLevel).HasPrecision(4, 2);
        });

        builder.Entity<Tenant>(e =>
        {
            e.ToTable("Tenants", "cfg");
            e.HasIndex(x => x.TenantCode).IsUnique();
            e.HasIndex(x => x.HostDomain).IsUnique().HasFilter("[HostDomain] IS NOT NULL");
            e.Property(x => x.TenantCode).HasMaxLength(24);
            e.Property(x => x.Name).HasMaxLength(200);
            e.Property(x => x.NameAm).HasMaxLength(200);
            e.Property(x => x.PrimaryContactEmail).HasMaxLength(200);
            e.Property(x => x.HostDomain).HasMaxLength(200);
            e.Property(x => x.DefaultFiscalYearLabel).HasMaxLength(80);
            e.Property(x => x.Notes).HasMaxLength(500);
            e.Property(x => x.RowVersion).IsRowVersion();
        });

        builder.Entity<HrisEmployeeSnapshot>(e =>
        {
            e.ToTable("HrisSnapshots", "org");
            e.HasIndex(x => new { x.SourceSystem, x.ExternalEmployeeId });
            e.Property(x => x.SourceSystem).HasMaxLength(60);
            e.Property(x => x.ExternalEmployeeId).HasMaxLength(64);
            e.Property(x => x.FullName).HasMaxLength(200);
            e.Property(x => x.Email).HasMaxLength(200);
            e.Property(x => x.JobTitle).HasMaxLength(150);
            e.Property(x => x.PositionCode).HasMaxLength(64);
            e.Property(x => x.Grade).HasMaxLength(32);
            e.Property(x => x.OrgUnitCode).HasMaxLength(64);
            e.Property(x => x.ManagerExternalId).HasMaxLength(64);
            e.Property(x => x.CostCenter).HasMaxLength(64);
            e.Property(x => x.EmploymentType).HasMaxLength(64);
            e.Property(x => x.SnapshotJson).HasMaxLength(4000);
            e.Property(x => x.AppliedException).HasMaxLength(1000);
        });

        // Multi-tenancy: shared database, tenant-scoped master data. Business records
        // inherit tenancy through OrgUnitId; these filters enforce row isolation at
        // the two roots (null TenantId = pre-tenantization / default data).
        builder.Entity<OrgUnit>().HasQueryFilter(u => u.TenantId == null || u.TenantId == _tenantContext.TenantId);
        builder.Entity<Employee>().HasQueryFilter(e => e.TenantId == null || e.TenantId == _tenantContext.TenantId);
        builder.Entity<Branch>().HasQueryFilter(b => b.TenantId == null || b.TenantId == _tenantContext.TenantId);
    }
}

public sealed class AuditAndDomainEventsInterceptor(
    IPublisher publisher,
    ICurrentUserContext currentUser) : SaveChangesInterceptor
{
    public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is BscDbContext db)
        {
            var actor = currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";
            var userName = currentUser.IsAuthenticated ? currentUser.Email : string.Empty;
            var auditEntries = db.ChangeTracker.Entries()
                .Where(e => e.Entity is not AuditLogEntry && e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                .Select(e => new AuditLogEntry
                {
                    ActorId = actor,
                    UserName = userName,
                    EntityName = e.Entity.GetType().Name,
                    EntityKey = e.Properties.FirstOrDefault(p => p.Metadata.IsPrimaryKey())?.CurrentValue?.ToString() ?? "NEW",
                    ActionType = e.State.ToString(),
                    Source = "Database",
                    Summary = $"{e.State} {e.Entity.GetType().Name}",
                    Succeeded = true,
                    ChangesJson = JsonSerializer.Serialize(
                        e.Properties.Where(p => p.IsModified || e.State == EntityState.Added)
                         .ToDictionary(
                             p => p.Metadata.Name,
                             p => BSC.Application.Governance.GlobalAuditSanitizer.IsSensitiveKey(p.Metadata.Name)
                                 ? (object?)"[REDACTED]"
                                 : p.CurrentValue)),
                    OccurredAtUtc = DateTime.UtcNow
                })
                .ToList();

            if (auditEntries.Count > 0)
                await db.AuditLogs.AddRangeAsync(auditEntries, cancellationToken);
        }

        return await base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override async ValueTask<int> SavedChangesAsync(
        SaveChangesCompletedEventData eventData,
        int result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null)
        {
            var aggregates = eventData.Context.ChangeTracker
                .Entries<AggregateRoot<long>>()
                .Where(e => e.Entity.DomainEvents.Count > 0)
                .Select(e => e.Entity)
                .ToList();

            foreach (var agg in aggregates)
            {
                var events = agg.DomainEvents.ToList();
                agg.ClearDomainEvents();
                foreach (var ev in events)
                    await publisher.Publish(ev, cancellationToken);
            }
        }
        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }
}
