namespace BSC.Shared;

public static class BscClaimTypes
{
    public const string EmployeeId = "EmployeeId";
    public const string OrgUnitId = "OrgUnitId";
    public const string CostCenter = "CostCenter";
    public const string FullName = "FullName";
    public const string Permission = "Permission";
    public const string DashboardPersona = "DashboardPersona";
}

public sealed record BscPermissionDescriptor(
    string Key,
    string Module,
    string Action,
    string Label,
    string Description);

public static class BscPermissions
{
    public const string DashboardView = "Dashboard.View";
    public const string DashboardAdmin = "Dashboard.Admin";
    public const string DashboardViewAll = "Dashboard.ViewAll";
    public const string DashboardExport = "Dashboard.Export";

    public const string StrategyMapsRead = "StrategyMaps.Read";
    public const string StrategyMapsCreate = "StrategyMaps.Create";
    public const string StrategyMapsUpdate = "StrategyMaps.Update";
    public const string StrategyMapsDelete = "StrategyMaps.Delete";
    public const string StrategyMapsApprove = "StrategyMaps.Approve";

    public const string ObjectivesRead = "Objectives.Read";
    public const string ObjectivesCreate = "Objectives.Create";
    public const string ObjectivesUpdate = "Objectives.Update";
    public const string ObjectivesDelete = "Objectives.Delete";
    public const string ObjectivesApprove = "Objectives.Approve";
    public const string ObjectivesReject = "Objectives.Reject";
    public const string ObjectivesExport = "Objectives.Export";
    public const string ObjectivesPrint = "Objectives.Print";

    public const string InitiativesRead = "Initiatives.Read";
    public const string InitiativesCreate = "Initiatives.Create";
    public const string InitiativesUpdate = "Initiatives.Update";
    public const string InitiativesDelete = "Initiatives.Delete";
    public const string InitiativesApprove = "Initiatives.Approve";
    public const string InitiativesReject = "Initiatives.Reject";
    public const string InitiativesExport = "Initiatives.Export";
    public const string InitiativesPrint = "Initiatives.Print";

    public const string KpisRead = "Kpis.Read";
    public const string KpisCreate = "Kpis.Create";
    public const string KpisUpdate = "Kpis.Update";
    public const string KpisDelete = "Kpis.Delete";
    public const string KpisExport = "Kpis.Export";

    public const string KpiTrackingRead = "KpiTracking.Read";
    public const string KpiTrackingCreate = "KpiTracking.Create";
    public const string KpiTrackingUpdate = "KpiTracking.Update";
    public const string KpiTrackingDelete = "KpiTracking.Delete";
    public const string KpiTrackingApprove = "KpiTracking.Approve";
    public const string KpiTrackingReject = "KpiTracking.Reject";

    public const string RisksRead = "Risks.Read";
    public const string RisksCreate = "Risks.Create";
    public const string RisksUpdate = "Risks.Update";
    public const string RisksDelete = "Risks.Delete";

    public const string CascadingRead = "Cascading.Read";
    public const string CascadingCreate = "Cascading.Create";
    public const string CascadingApprove = "Cascading.Approve";
    public const string CascadingReject = "Cascading.Reject";

    public const string PlanImportRead = "PlanImport.Read";
    public const string PlanImportCreate = "PlanImport.Create";
    public const string PlanImportApprove = "PlanImport.Approve";

    public const string AnalyticsRead = "Analytics.Read";
    public const string AnalyticsExport = "Analytics.Export";
    public const string AnalyticsPrint = "Analytics.Print";

    public const string AppraisalsRead = "Appraisals.Read";
    public const string AppraisalsCreate = "Appraisals.Create";
    public const string AppraisalsUpdate = "Appraisals.Update";
    public const string AppraisalsApprove = "Appraisals.Approve";
    public const string AppraisalsReject = "Appraisals.Reject";
    public const string AppraisalsPrint = "Appraisals.Print";

    public const string EpdmsRead = "Epdms.Read";
    public const string EpdmsCreate = "Epdms.Create";
    public const string EpdmsUpdate = "Epdms.Update";

    public const string EligibilityRead = "Eligibility.Read";
    public const string EligibilityCreate = "Eligibility.Create";
    public const string EligibilityUpdate = "Eligibility.Update";
    public const string EligibilityApprove = "Eligibility.Approve";

    public const string PipRead = "Pip.Read";
    public const string PipCreate = "Pip.Create";
    public const string PipUpdate = "Pip.Update";
    public const string PipApprove = "Pip.Approve";

    public const string Feedback360Read = "Feedback360.Read";
    public const string Feedback360Create = "Feedback360.Create";
    public const string Feedback360Update = "Feedback360.Update";

    public const string OrganizationRead = "Organization.Read";
    public const string OrganizationCreate = "Organization.Create";
    public const string OrganizationUpdate = "Organization.Update";
    public const string OrganizationDelete = "Organization.Delete";
    public const string OrganizationExport = "Organization.Export";
    public const string OrganizationPrint = "Organization.Print";

    public const string DelegationRead = "Delegation.Read";
    public const string DelegationCreate = "Delegation.Create";
    public const string DelegationDelete = "Delegation.Delete";

    public const string SettingsRead = "Settings.Read";
    public const string SettingsManageSettings = "Settings.ManageSettings";

    public const string GovernanceRead = "Governance.Read";
    public const string GovernanceCreate = "Governance.Create";
    public const string GovernanceUpdate = "Governance.Update";
    public const string GovernanceDelete = "Governance.Delete";

    public const string RbacRead = "Rbac.Read";
    public const string RbacCreate = "Rbac.Create";
    public const string RbacUpdate = "Rbac.Update";
    public const string RbacDelete = "Rbac.Delete";
    public const string RbacManageSettings = "Rbac.ManageSettings";

    // --- Enterprise enhancement modules (branches, approvals, document control,
    //     engagement, employee experience, platform) ---------------------------

    public const string BranchesRead = "Branches.Read";
    public const string BranchesCreate = "Branches.Create";
    public const string BranchesUpdate = "Branches.Update";
    public const string BranchesDelete = "Branches.Delete";
    public const string BranchesBulkTargets = "Branches.BulkTargets";
    public const string BranchesExport = "Branches.Export";

    public const string ApprovalsRead = "Approvals.Read";
    public const string ApprovalsSubmit = "Approvals.Submit";
    public const string ApprovalsAct = "Approvals.Act";
    public const string ApprovalsDelegate = "Approvals.Delegate";
    public const string ApprovalsConfigure = "Approvals.Configure";
    public const string ApprovalsCancel = "Approvals.Cancel";

    public const string EvidenceRead = "Evidence.Read";
    public const string EvidenceUpload = "Evidence.Upload";
    public const string EvidenceDownload = "Evidence.Download";
    public const string EvidenceManageVersions = "Evidence.ManageVersions";
    public const string EvidenceControl = "Evidence.Control";
    public const string EvidenceAccessReview = "Evidence.AccessReview";

    public const string NotificationPrefsRead = "NotificationPrefs.Read";
    public const string NotificationPrefsUpdate = "NotificationPrefs.Update";
    public const string NotificationTemplatesManage = "NotificationTemplates.Manage";
    public const string DiscussionsRead = "Discussions.Read";
    public const string DiscussionsParticipate = "Discussions.Participate";

    public const string CheckInsRead = "CheckIns.Read";
    public const string CheckInsCreate = "CheckIns.Create";
    public const string CheckInsRespond = "CheckIns.Respond";
    public const string CompetenciesRead = "Competencies.Read";
    public const string CompetenciesManage = "Competencies.Manage";
    public const string CompetenciesRate = "Competencies.Rate";
    public const string IdpRead = "Idp.Read";
    public const string IdpManage = "Idp.Manage";
    public const string RecognitionCreate = "Recognition.Create";
    public const string RecognitionRead = "Recognition.Read";
    public const string CalibrationRead = "Calibration.Read";
    public const string CalibrationManage = "Calibration.Manage";

    public const string PlatformFlagsManage = "Platform.FlagsManage";
    public const string PlatformApiClientsManage = "Platform.ApiClientsManage";
    public const string PlatformHrisSync = "Platform.HrisSync";
    public const string PlatformOutboxView = "Platform.OutboxView";
    public const string PlatformTenantsManage = "Platform.TenantsManage";

    public const string AnalyticsRiskView = "Analytics.RiskView";
    public const string AnalyticsWhatIf = "Analytics.WhatIf";
    public const string AnalyticsNaturalLanguage = "Analytics.NaturalLanguage";

    public const string NotificationsRead = "Notifications.Read";
    public const string NotificationsUpdate = "Notifications.Update";

    public static readonly IReadOnlyList<BscPermissionDescriptor> Catalog =
    [
        new(DashboardView, "Dashboard", "Read", "View Dashboard", "Access personal or scoped BSC dashboard."),
        new(DashboardAdmin, "Dashboard", "Manage Settings", "Admin Dashboard", "Access system administration widgets and enterprise governance overview."),
        new(DashboardViewAll, "Dashboard", "Read All", "Enterprise Dashboard Scope", "View enterprise-wide scores across all directorates and branches."),
        new(DashboardExport, "Dashboard", "Export", "Export Dashboard", "Export dashboard summaries and metrics."),

        new(StrategyMapsRead, "Strategy Maps", "Read", "View Strategy Maps", "Browse and inspect strategy maps and visual designer."),
        new(StrategyMapsCreate, "Strategy Maps", "Create", "Create Strategy Maps", "Create new strategy map blueprints."),
        new(StrategyMapsUpdate, "Strategy Maps", "Update", "Edit Strategy Maps", "Update strategy map definitions, perspective weights, and designer nodes."),
        new(StrategyMapsDelete, "Strategy Maps", "Delete", "Delete / Archive Strategy Maps", "Archive, restore, or delete strategy maps."),
        new(StrategyMapsApprove, "Strategy Maps", "Approve", "Approve Strategy Maps", "Approve and publish enterprise strategy maps."),

        new(ObjectivesRead, "Strategic Objectives", "Read", "View Objectives", "View strategic objectives and audit history."),
        new(ObjectivesCreate, "Strategic Objectives", "Create", "Create Objectives", "Create new strategic objectives."),
        new(ObjectivesUpdate, "Strategic Objectives", "Update", "Edit Objectives", "Edit objective details, weights, and assignments."),
        new(ObjectivesDelete, "Strategic Objectives", "Delete", "Delete / Archive Objectives", "Archive, restore, or permanently delete strategic objectives."),
        new(ObjectivesApprove, "Strategic Objectives", "Approve", "Approve Objectives", "Approve cascaded or submitted objectives."),
        new(ObjectivesReject, "Strategic Objectives", "Reject", "Reject Objectives", "Reject or return strategic objectives for revision."),
        new(ObjectivesExport, "Strategic Objectives", "Export", "Export Objectives", "Export strategic objectives register."),
        new(ObjectivesPrint, "Strategic Objectives", "Print", "Print Objectives", "Print strategic objectives register."),

        new(InitiativesRead, "Strategic Initiatives", "Read", "View Initiatives", "View strategic initiatives and nested action plans."),
        new(InitiativesCreate, "Strategic Initiatives", "Create", "Create Initiatives", "Create strategic initiatives and action plan items."),
        new(InitiativesUpdate, "Strategic Initiatives", "Update", "Edit Initiatives", "Edit initiative milestones, budgets, progress, and action plans."),
        new(InitiativesDelete, "Strategic Initiatives", "Delete", "Delete / Archive Initiatives", "Archive or permanently delete initiatives and action plans."),
        new(InitiativesApprove, "Strategic Initiatives", "Approve", "Approve Initiatives", "Approve strategic initiatives and action plans."),
        new(InitiativesReject, "Strategic Initiatives", "Reject", "Reject Initiatives", "Reject or return strategic initiatives for revision."),
        new(InitiativesExport, "Strategic Initiatives", "Export", "Export Initiatives", "Export strategic initiatives register."),
        new(InitiativesPrint, "Strategic Initiatives", "Print", "Print Initiatives", "Print strategic initiatives register."),

        new(KpisRead, "KPIs", "Read", "View KPIs", "View KPI definitions, formulas, and targets."),
        new(KpisCreate, "KPIs", "Create", "Create KPIs", "Create new KPI definitions."),
        new(KpisUpdate, "KPIs", "Update", "Edit KPIs", "Edit KPI definitions, scoring rules, and quarterly targets."),
        new(KpisDelete, "KPIs", "Delete", "Delete / Archive KPIs", "Archive, restore, or permanently delete KPI definitions."),
        new(KpisExport, "KPIs", "Export", "Export KPIs", "Export KPI catalog and targets."),

        new(KpiTrackingRead, "KPI Tracking", "Read", "View KPI Tracking", "View quarterly schedules and periodic KPI submissions."),
        new(KpiTrackingCreate, "KPI Tracking", "Create", "Submit KPI Actuals", "Record quarterly and periodic KPI actuals and attach evidence."),
        new(KpiTrackingUpdate, "KPI Tracking", "Update", "Edit KPI Actuals", "Edit unapproved periodic KPI performance records."),
        new(KpiTrackingDelete, "KPI Tracking", "Delete", "Delete KPI Actuals", "Delete unapproved periodic KPI submissions."),
        new(KpiTrackingApprove, "KPI Tracking", "Approve", "Approve KPI Actuals", "Approve and lock submitted KPI performance records."),
        new(KpiTrackingReject, "KPI Tracking", "Reject", "Reject KPI Actuals", "Return submitted KPI records for revision."),

        new(RisksRead, "Strategic Risks", "Read", "View Risks", "View strategic risks and mitigation plans."),
        new(RisksCreate, "Strategic Risks", "Create", "Create Risks", "Log new strategic risks."),
        new(RisksUpdate, "Strategic Risks", "Update", "Edit Risks", "Update risk severity, status, and corrective actions."),
        new(RisksDelete, "Strategic Risks", "Delete", "Delete / Archive Risks", "Archive or delete strategic risks."),

        new(CascadingRead, "Cascading", "Read", "View Cascading Tree", "View hierarchical cascading alignment and strategic gap analysis."),
        new(CascadingCreate, "Cascading", "Create", "Cascade Objectives & KPIs", "Create parent-child cascade links across tiers."),
        new(CascadingApprove, "Cascading", "Approve", "Approve Cascade Links", "Approve submitted cascading alignments."),
        new(CascadingReject, "Cascading", "Reject", "Reject Cascade Links", "Reject or remove cascading alignments."),

        new(PlanImportRead, "Plan 2019 Import", "Read", "View Plan Import", "View Plan 2019 import batches and planning cycles."),
        new(PlanImportCreate, "Plan 2019 Import", "Create", "Upload & Import Plans", "Preview and import Excel/CSV BSC plans and create cycles."),
        new(PlanImportApprove, "Plan 2019 Import", "Approve", "Transition Plan Workflow", "Approve and publish planning cycles."),

        new(AnalyticsRead, "Analytics & Reports", "Read", "View Analytics & Reports", "View 20-70-10 calibration, AI insights, and report builder."),
        new(AnalyticsExport, "Analytics & Reports", "Export", "Export Reports", "Export Excel, CSV, and PDF analytics reports."),
        new(AnalyticsPrint, "Analytics & Reports", "Print", "Print Reports", "Generate printable HTML/PDF report layouts."),

        new(AppraisalsRead, "Appraisals", "Read", "View Appraisals", "View employee performance appraisals."),
        new(AppraisalsCreate, "Appraisals", "Create", "Evaluate Appraisals", "Conduct and submit performance appraisals."),
        new(AppraisalsUpdate, "Appraisals", "Update", "Modify Appraisals", "Update or revert appraisal records."),
        new(AppraisalsApprove, "Appraisals", "Approve", "Second-Line Approve Appraisals", "Perform second-line appraisal approval and lock."),
        new(AppraisalsReject, "Appraisals", "Reject", "Revert Appraisals", "Revert locked or submitted appraisals."),
        new(AppraisalsPrint, "Appraisals", "Print", "Print Appraisals", "Print appraisal scorecards."),

        new(EpdmsRead, "EPDMS Check-Ins", "Read", "View Check-Ins", "View continuous monthly EPDMS check-ins."),
        new(EpdmsCreate, "EPDMS Check-Ins", "Create", "Create Check-Ins", "Record monthly EPDMS progress check-ins."),
        new(EpdmsUpdate, "EPDMS Check-Ins", "Update", "Sign Check-Ins", "Sign off and update EPDMS check-ins."),

        new(EligibilityRead, "BSC Eligibility", "Read", "View Eligibility", "View employee BSC eligibility status."),
        new(EligibilityCreate, "BSC Eligibility", "Create", "Evaluate Eligibility", "Run period eligibility evaluation."),
        new(EligibilityUpdate, "BSC Eligibility", "Update", "Override Eligibility", "Override or bulk update eligibility."),
        new(EligibilityApprove, "BSC Eligibility", "Approve", "Approve Eligibility", "Approve eligibility determinations."),

        new(PipRead, "PIP (4-Day SLA)", "Read", "View PIPs", "View Performance Improvement Plans."),
        new(PipCreate, "PIP (4-Day SLA)", "Create", "Create PIPs", "Open new Performance Improvement Plans."),
        new(PipUpdate, "PIP (4-Day SLA)", "Update", "Acknowledge / Update PIPs", "Acknowledge or update PIP progress."),
        new(PipApprove, "PIP (4-Day SLA)", "Approve", "Close / Approve PIPs", "Approve PIP completion."),

        new(Feedback360Read, "360° Feedback", "Read", "View 360 Feedback", "View 360 feedback cycles and responses."),
        new(Feedback360Create, "360° Feedback", "Create", "Create 360 Cycles", "Create and launch 360 feedback cycles."),
        new(Feedback360Update, "360° Feedback", "Update", "Submit 360 Feedback", "Submit or update 360 feedback evaluations."),

        new(OrganizationRead, "Organization Structure", "Read", "View Org Structure", "View organizational units, hierarchy tree, and staff directory."),
        new(OrganizationCreate, "Organization Structure", "Create", "Create Org Units & Staff", "Create organizational units and employees."),
        new(OrganizationUpdate, "Organization Structure", "Update", "Edit Org Units & Staff", "Edit organizational units, hierarchy, and employee records."),
        new(OrganizationDelete, "Organization Structure", "Delete", "Delete Org Units & Staff", "Delete or archive organizational units and employees."),
        new(OrganizationExport, "Organization Structure", "Export", "Export Org Structure", "Export organizational structure to Excel/PDF."),
        new(OrganizationPrint, "Organization Structure", "Print", "Print Org Structure", "Print organizational structure directory."),

        new(DelegationRead, "Acting Delegations", "Read", "View Delegations", "View active acting delegation windows."),
        new(DelegationCreate, "Acting Delegations", "Create", "Grant Delegations", "Grant temporary acting role delegations."),
        new(DelegationDelete, "Acting Delegations", "Delete", "Revoke Delegations", "Revoke active acting delegations."),

        new(SettingsRead, "System Settings", "Read", "View System Settings", "View enterprise system settings and Ethiopian calendar settings."),
        new(SettingsManageSettings, "System Settings", "Manage Settings", "Manage System Settings", "Modify enterprise settings, perspective weights, workflow gates, and holidays."),

        new(GovernanceRead, "Periods & Catalogs", "Read", "View Periods & Catalogs", "View reporting periods, rating bands, and standard catalogs."),
        new(GovernanceCreate, "Periods & Catalogs", "Create", "Create Periods & Catalogs", "Add reporting periods, rating bands, and standard catalog entries."),
        new(GovernanceUpdate, "Periods & Catalogs", "Update", "Edit Periods & Catalogs", "Update reporting periods, rating bands, and standard catalogs."),
        new(GovernanceDelete, "Periods & Catalogs", "Delete", "Delete Periods & Catalogs", "Delete reporting periods, rating bands, and standard catalogs."),

        new(RbacRead, "Roles & Permissions", "Read", "View Roles & Users", "View centralized RBAC roles, permissions matrix, and user assignments."),
        new(RbacCreate, "Roles & Permissions", "Create", "Create Roles & Users", "Create new roles and provision user accounts."),
        new(RbacUpdate, "Roles & Permissions", "Update", "Update Roles & User Access", "Assign multiple roles and granular permissions to roles/users."),
        new(RbacDelete, "Roles & Permissions", "Delete", "Delete Roles", "Remove non-system roles."),
        new(RbacManageSettings, "Roles & Permissions", "Manage Settings", "Manage Security Policy", "Configure full RBAC matrix and lock/unlock accounts."),

        new(NotificationsRead, "Notifications", "Read", "View Notifications", "View governance notifications and alerts."),
        new(NotificationsUpdate, "Notifications", "Update", "Acknowledge Notifications", "Mark notifications as read."),

        // Enterprise enhancement modules
        new(BranchesRead, "Branch Management", "Read", "View Branches", "View branches, zones, regions, and branch league tables."),
        new(BranchesCreate, "Branch Management", "Create", "Register Branches", "Register regions, zones, and branches."),
        new(BranchesUpdate, "Branch Management", "Update", "Edit Branches", "Edit branch details, management assignments, and status."),
        new(BranchesDelete, "Branch Management", "Delete", "Archive Branches", "Archive or restore branches and geographic nodes."),
        new(BranchesBulkTargets, "Branch Management", "Bulk Targets", "Bulk Target Assignment", "Assign KPI targets across hundreds of branches in one operation."),
        new(BranchesExport, "Branch Management", "Export", "Export Branch Data", "Export branch registers and rankings to Excel/PDF."),

        new(ApprovalsRead, "Approval Engine", "Read", "View Approvals", "View the approval inbox, request history, and approval matrix."),
        new(ApprovalsSubmit, "Approval Engine", "Submit", "Submit Approvals", "Submit business objects into the configurable approval workflow."),
        new(ApprovalsAct, "Approval Engine", "Act", "Approve / Reject", "Approve or reject approval tasks assigned to your role or yourself."),
        new(ApprovalsDelegate, "Approval Engine", "Delegate", "Delegate Approvals", "Delegate pending approval tasks to another employee."),
        new(ApprovalsConfigure, "Approval Engine", "Configure", "Configure Approval Matrix", "Configure multi-level approval matrix rules, SLAs and escalation."),
        new(ApprovalsCancel, "Approval Engine", "Cancel", "Cancel Approvals", "Cancel pending approval requests you submitted."),

        new(EvidenceRead, "Evidence & Documents", "Read", "View Evidence", "View controlled evidence documents within your scope."),
        new(EvidenceUpload, "Evidence & Documents", "Upload", "Upload Evidence", "Upload and version evidence documents."),
        new(EvidenceDownload, "Evidence & Documents", "Download", "Download Evidence", "Download evidence documents (audited)."),
        new(EvidenceManageVersions, "Evidence & Documents", "Manage Versions", "Manage Document Versions", "Check documents in/out and promote new versions."),
        new(EvidenceControl, "Evidence & Documents", "Control", "Document Control", "Apply retention policies, legal hold, and disposal."),
        new(EvidenceAccessReview, "Evidence & Documents", "Access Review", "User Access Reviews", "Run SoD checks and periodic user access reviews."),

        new(NotificationPrefsRead, "Engagement", "Read", "View Notification Settings", "View notification templates and personal preferences."),
        new(NotificationPrefsUpdate, "Engagement", "Update", "Update Notification Settings", "Update personal notification preferences."),
        new(NotificationTemplatesManage, "Engagement", "Manage Templates", "Manage Templates", "Manage bilingual notification templates."),
        new(DiscussionsRead, "Engagement", "Read", "View Discussions", "View discussion threads on objectives, KPIs, and evaluations."),
        new(DiscussionsParticipate, "Engagement", "Participate", "Participate in Discussions", "Comment, @mention colleagues, and collaborate in threads."),

        new(CheckInsRead, "Employee Experience", "Read", "View Check-ins", "View continuous check-ins within your scope."),
        new(CheckInsCreate, "Employee Experience", "Create", "Submit Check-ins", "Submit lightweight continuous check-ins."),
        new(CheckInsRespond, "Employee Experience", "Respond", "Respond to Check-ins", "Respond to check-ins as the assigned manager."),
        new(CompetenciesRead, "Employee Experience", "Read", "View Competencies", "View the competency catalog and ratings."),
        new(CompetenciesManage, "Employee Experience", "Manage", "Manage Competencies", "Manage the competency catalog."),
        new(CompetenciesRate, "Employee Experience", "Rate", "Rate Competencies", "Record competency ratings for employees."),
        new(IdpRead, "Employee Experience", "Read", "View IDPs", "View individual development plans within your scope."),
        new(IdpManage, "Employee Experience", "Manage", "Manage IDPs", "Create and update individual development plans."),
        new(RecognitionCreate, "Employee Experience", "Create", "Give Recognition", "Award recognition to colleagues."),
        new(RecognitionRead, "Employee Experience", "Read", "View Recognition", "View recognition awards."),
        new(CalibrationRead, "Employee Experience", "Read", "View Calibration", "View calibration sessions and adjustments."),
        new(CalibrationManage, "Employee Experience", "Manage", "Manage Calibration", "Facilitate calibration sessions and record adjustments."),

        new(PlatformFlagsManage, "Platform", "Manage Flags", "Manage Feature Flags", "Enable/disable features and control rollout."),
        new(PlatformApiClientsManage, "Platform", "Manage API Clients", "Manage API Clients", "Issue and revoke system-to-system API keys."),
        new(PlatformHrisSync, "Platform", "HRIS Sync", "Run HRIS Synchronization", "Trigger and review HRIS employee master-data sync."),
        new(PlatformOutboxView, "Platform", "View Outbox", "View Integration Outbox", "Inspect and retry the integration event outbox."),
        new(PlatformTenantsManage, "Platform", "Manage Tenants", "Manage Tenants", "Register tenants, assign host domains, and control tenant status."),

        new(AnalyticsRiskView, "Analytics", "Risk View", "Predictive Risk", "View predictive performance risk scores and anomaly detection."),
        new(AnalyticsWhatIf, "Analytics", "What-if", "What-if Analysis", "Run strategic what-if scenario analysis."),
        new(AnalyticsNaturalLanguage, "Analytics", "Ask", "Natural-language Queries", "Ask business questions in natural language.")
    ];

    public static IReadOnlyList<string> AllKeys { get; } = Catalog.Select(c => c.Key).ToArray();

    public static IReadOnlyList<string> GetDefaultPermissionsForRole(string roleName)
    {
        if (string.Equals(roleName, PmsRoles.SuperAdmin, StringComparison.OrdinalIgnoreCase))
            return AllKeys;

        if (string.Equals(roleName, PmsRoles.CorporateHr, StringComparison.OrdinalIgnoreCase))
            return AllKeys.Where(k => k != RbacDelete).ToArray();

        if (string.Equals(roleName, PmsRoles.CorporateVp, StringComparison.OrdinalIgnoreCase))
            return
            [
                DashboardView, DashboardAdmin, DashboardViewAll, DashboardExport,
                StrategyMapsRead, StrategyMapsCreate, StrategyMapsUpdate, StrategyMapsDelete, StrategyMapsApprove,
                ObjectivesRead, ObjectivesCreate, ObjectivesUpdate, ObjectivesDelete, ObjectivesApprove, ObjectivesReject, ObjectivesExport, ObjectivesPrint,
                InitiativesRead, InitiativesCreate, InitiativesUpdate, InitiativesDelete, InitiativesApprove, InitiativesReject, InitiativesExport, InitiativesPrint,
                KpisRead, KpisCreate, KpisUpdate, KpisDelete, KpisExport,
                KpiTrackingRead, KpiTrackingCreate, KpiTrackingUpdate, KpiTrackingApprove, KpiTrackingReject,
                RisksRead, RisksCreate, RisksUpdate, RisksDelete,
                CascadingRead, CascadingCreate, CascadingApprove, CascadingReject,
                PlanImportRead, PlanImportCreate, PlanImportApprove,
                AnalyticsRead, AnalyticsExport, AnalyticsPrint,
                AppraisalsRead, AppraisalsApprove, AppraisalsPrint,
                EligibilityRead, PipRead, Feedback360Read,
                OrganizationRead, OrganizationExport, OrganizationPrint,
                DelegationRead, DelegationCreate, DelegationDelete,
                NotificationsRead, NotificationsUpdate,
                BranchesRead, BranchesCreate, BranchesUpdate, BranchesDelete, BranchesBulkTargets, BranchesExport,
                ApprovalsRead, ApprovalsSubmit, ApprovalsAct, ApprovalsDelegate, ApprovalsConfigure, ApprovalsCancel,
                EvidenceRead, EvidenceUpload, EvidenceDownload, EvidenceManageVersions, EvidenceControl, EvidenceAccessReview,
                NotificationPrefsRead, NotificationPrefsUpdate, NotificationTemplatesManage, DiscussionsRead, DiscussionsParticipate,
                CheckInsRead, CheckInsCreate, CheckInsRespond,
                CompetenciesRead, CompetenciesManage, CompetenciesRate, IdpRead, IdpManage,
                RecognitionRead, RecognitionCreate, CalibrationRead, CalibrationManage,
                PlatformFlagsManage, PlatformApiClientsManage, PlatformHrisSync, PlatformOutboxView, PlatformTenantsManage,
                AnalyticsRiskView, AnalyticsWhatIf, AnalyticsNaturalLanguage
            ];

        if (string.Equals(roleName, PmsRoles.Director, StringComparison.OrdinalIgnoreCase))
            return
            [
                DashboardView, DashboardViewAll, DashboardExport,
                StrategyMapsRead, StrategyMapsCreate, StrategyMapsUpdate,
                ObjectivesRead, ObjectivesCreate, ObjectivesUpdate, ObjectivesApprove, ObjectivesReject, ObjectivesExport, ObjectivesPrint,
                InitiativesRead, InitiativesCreate, InitiativesUpdate, InitiativesApprove, InitiativesReject, InitiativesExport, InitiativesPrint,
                KpisRead, KpisCreate, KpisUpdate, KpisExport,
                KpiTrackingRead, KpiTrackingCreate, KpiTrackingUpdate, KpiTrackingApprove, KpiTrackingReject,
                RisksRead, RisksCreate, RisksUpdate,
                CascadingRead, CascadingCreate, CascadingApprove, CascadingReject,
                PlanImportRead, PlanImportCreate,
                AnalyticsRead, AnalyticsExport, AnalyticsPrint,
                AppraisalsRead, AppraisalsCreate, AppraisalsApprove, AppraisalsPrint,
                EpdmsRead, EpdmsCreate, EpdmsUpdate,
                EligibilityRead, PipRead, PipCreate, PipUpdate,
                Feedback360Read, Feedback360Create, Feedback360Update,
                OrganizationRead, OrganizationCreate, OrganizationUpdate, OrganizationExport, OrganizationPrint,
                DelegationRead, DelegationCreate,
                NotificationsRead, NotificationsUpdate
            ];

        if (string.Equals(roleName, PmsRoles.Manager, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(roleName, PmsRoles.BranchManager, StringComparison.OrdinalIgnoreCase))
            return
            [
                DashboardView, DashboardExport,
                StrategyMapsRead,
                ObjectivesRead, ObjectivesCreate, ObjectivesUpdate, ObjectivesExport, ObjectivesPrint,
                InitiativesRead, InitiativesCreate, InitiativesUpdate, InitiativesApprove, InitiativesReject, InitiativesExport, InitiativesPrint,
                KpisRead, KpisCreate, KpisUpdate, KpisExport,
                KpiTrackingRead, KpiTrackingCreate, KpiTrackingUpdate, KpiTrackingApprove, KpiTrackingReject,
                RisksRead, RisksCreate, RisksUpdate,
                CascadingRead, CascadingCreate, CascadingApprove,
                AnalyticsRead, AnalyticsExport,
                AppraisalsRead, AppraisalsCreate,
                EpdmsRead, EpdmsCreate, EpdmsUpdate,
                PipRead, PipCreate, PipUpdate,
                Feedback360Read, Feedback360Create, Feedback360Update,
                DelegationRead, DelegationCreate,
                NotificationsRead, NotificationsUpdate,
                BranchesRead, BranchesExport,
                ApprovalsRead, ApprovalsSubmit, ApprovalsAct, ApprovalsDelegate,
                EvidenceRead, EvidenceUpload, EvidenceDownload,
                NotificationPrefsRead, NotificationPrefsUpdate, DiscussionsRead, DiscussionsParticipate,
                CheckInsRead, CheckInsCreate, CheckInsRespond,
                CompetenciesRead, CompetenciesRate, IdpRead, IdpManage, RecognitionRead, RecognitionCreate,
                AnalyticsRiskView, AnalyticsWhatIf, AnalyticsNaturalLanguage
            ];

        if (string.Equals(roleName, PmsRoles.TeamLeader, StringComparison.OrdinalIgnoreCase))
            return
            [
                DashboardView,
                StrategyMapsRead,
                ObjectivesRead,
                InitiativesRead, InitiativesUpdate,
                KpisRead,
                KpiTrackingRead, KpiTrackingCreate, KpiTrackingUpdate,
                RisksRead, RisksCreate, RisksUpdate,
                CascadingRead,
                AnalyticsRead,
                AppraisalsRead,
                EpdmsRead, EpdmsCreate, EpdmsUpdate,
                PipRead, Feedback360Read, Feedback360Update,
                NotificationsRead, NotificationsUpdate
            ];

        if (string.Equals(roleName, PmsRoles.DivisionalHrMgmt, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(roleName, PmsRoles.DivisionalHrNonMgmt, StringComparison.OrdinalIgnoreCase))
            return
            [
                DashboardView, DashboardExport,
                StrategyMapsRead, ObjectivesRead, InitiativesRead, KpisRead, KpiTrackingRead,
                CascadingRead, AnalyticsRead, AnalyticsExport, AnalyticsPrint,
                AppraisalsRead, AppraisalsPrint,
                EpdmsRead, EligibilityRead, EligibilityCreate, EligibilityUpdate,
                PipRead, Feedback360Read,
                OrganizationRead, OrganizationExport,
                NotificationsRead, NotificationsUpdate
            ];

        // Non_ManagementEmployee or default role
        return
        [
            DashboardView,
            StrategyMapsRead,
            ObjectivesRead,
            InitiativesRead,
            KpisRead,
            KpiTrackingRead, KpiTrackingCreate,
            RisksRead,
            CascadingRead,
            AppraisalsRead,
            EpdmsRead, EpdmsCreate,
            PipRead, PipUpdate,
            Feedback360Read, Feedback360Update,
            NotificationsRead, NotificationsUpdate,
            NotificationPrefsRead, NotificationPrefsUpdate,
            DiscussionsRead, DiscussionsParticipate,
            CheckInsRead, CheckInsCreate,
            CompetenciesRead, IdpRead, IdpManage,
            RecognitionRead,
            EvidenceRead, EvidenceUpload, EvidenceDownload,
            ApprovalsRead, ApprovalsSubmit
        ];
    }

    public static string ResolveDashboardPersona(IEnumerable<string> roles, IEnumerable<string> permissions)
    {
        var roleSet = new HashSet<string>(roles, StringComparer.OrdinalIgnoreCase);
        var permSet = new HashSet<string>(permissions, StringComparer.OrdinalIgnoreCase);

        if (permSet.Contains(DashboardAdmin) ||
            permSet.Contains(SettingsManageSettings) ||
            permSet.Contains(RbacManageSettings) ||
            roleSet.Contains(PmsRoles.SuperAdmin) ||
            roleSet.Contains(PmsRoles.CorporateHr))
        {
            return "Admin";
        }

        if (roleSet.Contains(PmsRoles.CorporateVp) ||
            roleSet.Contains(PmsRoles.Director) ||
            roleSet.Contains(PmsRoles.Manager) ||
            roleSet.Contains(PmsRoles.BranchManager) ||
            roleSet.Contains(PmsRoles.TeamLeader) ||
            permSet.Contains(KpiTrackingApprove))
        {
            return "Manager";
        }

        return "Employee";
    }
}
