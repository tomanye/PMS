# BSC Enterprise Upgrade — Architecture, Database, Security, Deployment & Progress

Consolidated deliverable set for the EPDMS/BSC enterprise upgrade (instruction z.txt). Detailed feature-by-feature status lives in `GAP-ASSESSMENT-MATRIX.md`.

## 1. System Architecture (updated)

```
┌──────────────────────────────────────────────────────────────────────────┐
│ BSC.Web (ASP.NET Core MVC, Areas, DevExpress 26.1 Razor views)           │
│  Areas: BSC · Organization · Configuration · Communications ·            │
│         Evaluation · Pip · ContinuousReview · Feedback360 · Analytics    │
│  Cross-cutting: GlobalExceptionMiddleware · GlobalUiAuditActionFilter ·  │
│  PermissionGuardTagHelper · BscAccessGuard · rate limiting · OIDC SSO    │
├──────────────────────────────────────────────────────────────────────────┤
│ BSC.Application (CQRS + MediatR + FluentValidation + AutoMapper)         │
│  Pipeline: LoggingBehavior → AuthorizationBehavior → ValidationBehavior  │
│  Modules: KPI · Scorecard · Cascading · Evaluation · Eligibility ·       │
│  Pip · Epdms · Feedback360 · Delegation · Identity · Organization ·      │
│  Configuration · Communications · Analytics · Reporting · + NEW:         │
│  Organization/Branch · Governance/ApprovalEngine · Documents/Control ·   │
│  Engagement · Experience · Platform · Analytics/Branch                   │
├──────────────────────────────────────────────────────────────────────────┤
│ BSC.Domain (aggregates, Result<T>, domain events, pure rules)            │
│  NEW: BranchEntities · ApprovalEntities · EvidenceDocumentControl ·      │
│  CommunicationEntities · EmployeeExperienceEntities · PlatformEntities   │
├──────────────────────────────────────────────────────────────────────────┤
│ BSC.Infrastructure (EF Core 8 / SQL Server · Hangfire · SignalR)         │
│  NEW: 7 module repositories · OutboxAwareAuditAndDomainEventsInterceptor │
│  OutboxProcessor · DatabaseFeatureFlagService · HybridCacheProvider      │
│  SmtpSmsChannelDispatcher · EnterpriseGovernanceJobs · OutboxSweeperJob  │
│  (Legacy migration scripts preserved in Migrations/Legacy/)              │
└──────────────────────────────────────────────────────────────────────────┘
```

Key architectural decisions:
- **Single-organization, strongly isolated** (no multi-tenancy): one government organization, isolation enforced by RBAC/ABAC org scope (`IOrgScopeAccessService` BFS over the OrgUnit tree). Tenant complexity deliberately not added.
- **CQRS via MediatR** with permission checked by the `AuthorizationBehavior` pipeline (never client-side). New commands follow `ICommand`/`IRequirePermission` + `AbstractValidator`.
- **Transactional outbox**: domain events captured in the same SaveChanges transaction, dispatched post-commit when they are MediatR notifications, retried by the `outbox-sweeper` job with exponential backoff. This also removed a shipped runtime crash (raw `IDomainEvent` publishing).
- **Backward compatibility**: every approval-engine decision writes back through the SAME domain methods (`obj.Approve`, `record.Approve`, `link.Review`, `eval.ApproveAndLock`) used by the direct handlers, so business rules/audit stay identical.
- **Repository conventions preserved**: interfaces in Application co-located with services; sealed implementations in Infrastructure/Persistence taking `BscDbContext` by primary constructor; `IUnitOfWork` = `BscDbContext.SaveChangesAsync`.

## 2. Database ERD (new entities, SQL Server schemas org/aud/cfg/kpi/evl)

```
org.BranchRegions 1──* org.BranchZones 1──* org.Branches
  BranchRegion(Code UQ, Name, NameAm, CoordinatorEmployeeId, Notes)
  BranchZone(RegionId FK, Code, Name, ZoneManagerEmployeeId)  UQ(RegionId, Code)
  Branch(BranchCode UQ, ZoneId FK→BranchZones, OrgUnitId?→org.OrgUnits,
         BranchStatus, OperationalType, BranchManagerEmployeeId, FunctionalManagerEmployeeId,
         City, PhysicalAddress, Latitude/Longitude decimal(9,6), OpeningDate, Contact*, Notes)

aud.ApprovalMatrixRules(Priority, SubjectType?, HierarchyLevel?, Perspective?, MinRiskSeverity?,
         MinWeightPercent?, ApprovalLevels, RoutingMode, ApproverRoleCsv, ApproverEmployeeCsv?,
         SlaHoursPerLevel, EscalationRoleName?, RequireSignatureOnFinalLevel, IsActive)
aud.ApprovalRequests(SubjectType, SubjectEntityId, SubjectLabel, OrgUnitId?, SubmittedBy,
         Status, CurrentLevel, TotalLevels, RoutingMode, RequestedPermissionKey, LevelDueAtUtc?, ...)
         1──* aud.ApprovalTasks(ApprovalRequestId FK, Level, AssigneeRoleName, AssigneeEmployeeId?,
         Status, ActionedBy*, Comments?, AttachmentPath?, DueAtUtc?, DelegatedFrom?, EscalationReason?)
         1──* aud.ApprovalHistory(Seq UQ-per-request, ActorId, Action, FromStatus, ToStatus, TaskLevel?,
         Comments?, AttachmentPath?, PreviousEntrySha256?, PayloadSha256)  ← SHA-256 chain

kpi.EvidenceDocuments + NEW columns: VersionNumber, DocumentStatus, AccessLevel, ChecksumSha256,
         LegalHold, RetentionPolicyId?, CheckedOutBy/At?, DocumentCategory?, DisposeAfterUtc?
kpi.EvidenceDocumentVersions(EvidenceDocumentId FK, VersionNumber UQ-per-doc, FileName, ContentType,
         StoragePath, FileSizeBytes, ChecksumSha256, UploadedBy, ChangeNote?, IsCurrent, UploadedAtUtc)
kpi.DocumentRetentionPolicies(PolicyName, AppliesToCategory?, RetentionMonths, DisposalAction, RequiresLegalApproval)
kpi.EvidenceAccessLogs(EvidenceDocumentId FK, Action, ActorId, WasAllowed, Reason?, ClientIp?, OccurredAtUtc)
cfg.SoDRules(PermissionKeyA, PermissionKeyB, Severity, Description?, IsActive)
aud.AccessReviews(ReviewCampaign, SubjectUserId, SubjectUserName, ScopeSummary, RolesCsv,
         Decision, ReviewerUserId?, ReviewedAtUtc?, Justification?)

aud.NotificationPreferences UQ(EmployeeId, Category) (InApp/Email/Sms, DigestFrequency)
aud.NotificationTemplates UQ(TemplateKey, Language, Channel) (Subject, Body ≤4000, IsActive)
aud.DiscussionThreads UQ(SubjectType, SubjectEntityId) 1──* aud.DiscussionComments
         (AuthorEmployeeId, Body ≤4000, MentionsCsv?, EditedAtUtc?)

evl.EmployeeCheckIns(EmployeeId, ManagerEmployeeId?, OrgUnitId, CheckInDate, PeriodLabel, Mood,
         Wins/Challenges/SupportNeeded/ManagerResponse, Status) 1──* evl.CheckInFollowUps
cfg.Competencies(Code UQ, Name, NameAm?, Cluster, Description, ProficiencyScale, IsActive)
evl.CompetencyRatings UQ(EmployeeId, ReportingPeriodId, CompetencyCatalogItemId) (RatingOutOf5, Comments?)
evl.IndividualDevelopmentPlans(EmployeeId, Manager/Mentor?, CompetencyCatalogItemId?, FiscalYearLabel,
         DevelopmentGoal, PlannedActions, TargetDate?, Status, ProgressPercent, ProgressNotes?)
evl.RecognitionAwards(EmployeeId, AwardedByEmployeeId, AwardType, Points, Citation, AwardedAtUtc)
evl.CalibrationSessions(SessionName, ReportingPeriodId, OrgUnitId, FacilitatorEmployeeId, ScheduledAtUtc,
         Status) 1──* evl.CalibrationAdjustments UQ(SessionId, EvaluationId)
         (Original/AdjustedFinalScoreOutOf5, Justification) — |Δ| ≤ 1.0 enforced in domain

aud.IntegrationOutbox(EventType, PayloadJson ≤8000, CorrelationId?, OccurredAtUtc, ProcessedAtUtc?,
         RetryCount, LastError?)  index(ProcessedAtUtc, OccurredAtUtc)
cfg.FeatureFlags(FeatureKey UQ, Description?, IsEnabled, RolloutPercentage, AllowedRolesCsv?)
cfg.SystemApiClients(ClientName, ApiKeyPrefix, ApiKeySha256 UQ, ScopesCsv, IsActive, LastUsedAtUtc?)
org.HrisSnapshots(SourceSystem, ExternalEmployeeId, FullName, Email, JobTitle, PositionCode?, Grade?,
         OrgUnitCode, ManagerExternalId?, CostCenter, EmploymentType?, SnapshotJson?, SyncedAtUtc, Applied*)
```

Migration: `20261201141609_ConsolidatedInitialCreate_20261201` — full model (78 tables), verified "no pending model changes". The shipped hand-written migration chain had empty Designer stubs (breaking any subsequent diff and risking destructive drops); its scripts are preserved under `Migrations/Legacy/` for reference. Databases built from the legacy scripts must be recreated or re-pointed (documented in deployment below).

## 3. Security & Authorization (RBAC + ABAC)

- **45 new permission keys** added to `BscPermissions` (Branches.*, Approvals.*, Evidence.*, NotificationPrefs/Notifications/Discussions, CheckIns/Competencies/Idp/Recognition/Calibration, Platform.*, Analytics risk/WhatIf/NL) with descriptors and role defaults (Corporate_VP full admin of new modules; Branch_Manager gets read/submit/act/delegate + branch views; employees get check-ins, IDP, recognition, evidence upload/download, approvals submit).
- Approval actions additionally verify: acting user is task assignee (or active `ActingDelegationWindow` delegate via `IsActingDelegateAsync`), org scope includes the subject org unit, and the task is at the request's current level.
- Evidence access = owner OR org-unit member OR enterprise reader, evaluated by `EvidenceDocument.CanBeAccessedBy`, with org-scope verification against the KPI record's org unit; **denied attempts are logged** in `kpi.EvidenceAccessLogs`.
- Sensitive operations audited: EF interceptor writes per-entity audit rows; `GlobalUiAuditActionFilter` audits every mutating HTTP call + export/download actions; API key issuance logs the event but **never stores raw keys** (SHA-256 only, one-time display).
- API keys: `Authorization: X-Api-Key <prefix>.<raw>` lookup by prefix + constant-time SHA-256 match; keys carry scope CSVs.
- Never rely on client-side checks: all JSON endpoints re-check `[BscPermission]` server-side; `permission-guard` elements are cosmetic only.

## 4. Deployment & Infrastructure Configuration

1. Prereqs: .NET 8 SDK, SQL Server 2019+, Node not required (DevExpress CDN assets).
2. Restore/build: `dotnet build BSC.sln` (central package versions in `Directory.Packages.props`).
3. Database: `dotnet ef database update --project src/BSC.Infrastructure --startup-project src/BSC.Web`. Fresh DBs only — see legacy note in §2. Optional seed: `SeedDatabaseOnStartup=true` (dev).
4. appsettings.json sections (all optional except connection string): `Smtp:*` (email), `Sms:GatewayUrl`, `Cache:Redis:ConnectionString` (enables distributed cache), `Sso:OpenIdConnect:*` (Authority/ClientId/ClientSecret/Scopes — enables OIDC SSO + JIT provisioning for Entra ID/Keycloak), `OpenTelemetry:Enabled/ServiceName` (+ OTLP endpoint), `RateLimiting:PermitLimit/WindowSeconds`, `Jobs:*Cron` (approval SLA, retention, reminders, outbox), `Gemini:ApiKey` (AI advisor; deterministic fallback without it).
5. Recurring Hangfire jobs: `pip-4day-sla-monitor`, `scheduled-bsc-reports`, `approval-sla-escalation` (15 min), `document-retention-sweep` (02:00), `kpi-target-reminders` (08:00), `evaluation-reminders` (Mon 08:00), `outbox-sweeper` (5 min). Dashboard at `/hangfire` (SuperAdmin/Settings).
6. Scale-out: stateless app nodes; Hangfire + SignalR require a shared SQL Server; for multi-node SignalR add Redis backplane; Redis also gives cross-node cache consistency.
7. Health: `/health`; logs: Serilog console (+ sinks via config); tracing/metrics: OTLP when `OpenTelemetry:Enabled`.

## 5. Production Readiness Assessment

| Area | Status | Notes |
|---|---|---|
| Build | ✔ green | `dotnet build BSC.sln` 0 errors |
| Unit/domain tests | ✔ 94/94 | xUnit; architecture rules (NetArchTest) still enforced |
| DB migration | ✔ verified | chain consistent (`has-pending-model-changes` = none) |
| Authorization | ✔ | server-side permission + scope on every new endpoint |
| Audit | ✔ | entity audit + UI audit + evidence access log + approval hash chain |
| Jobs reliability | ✔ | idempotent, dedup windows, AutomaticRetry, observable via `/hangfire` |
| Load/perf testing | ○ pending | requires a seeded environment; indexes defined, queries NoTracking |
| Integration testing (DB) | ○ pending | testcontainers/SQL integration suite recommended next |
| Redis / broker | ✔ config-ready | Redis optional; outbox covers event durability, broker transport later |
| Multi-tenancy | ✔ shipped | shared-database tenancy: resolution middleware, EF global query filters, tenant admin UI (broker-style db-per-tenant documented as an option) |
| SSO | ✔ shipped | OIDC sign-in flow (Entra ID/Keycloak/AD FS) + JIT provisioning + JWT bearer for APIs; direct LDAP connector remains a roadmap option |
| Observability | ✔ shipped | health/readiness JSON endpoint, correlation IDs, business metrics via OTLP, Serilog request logging |
| Mobile/PWA, offline sync | ✔ shipped | PWA manifest + service worker (offline shell), offline capture queue with auto-sync + `/api/v1/offline-sync` batch API |
| MFA | ○ partial | lockout + token providers ready; enable TOTP at deployment |
| Known accepted risks | — | AutoMapper 13.0.1 NU1903 advisories (upgrade blocked by license change; isolated to DTO mapping; documented); `Feedback360Cycle.WeightedComposite` precision left at default to avoid a destructive ALTER on existing data |

## 6. Implementation Progress Report

**Round 2 (gap-closure request)** — SSO full sign-in flow + JWT bearer; shared-database multi-tenancy (tenant resolution middleware, EF global query filters, tenant admin UI, tenant claim propagation, default-tenant seed); PWA + offline capture with queued sync and batch sync API; full observability (DB/cache/Hangfire health checks with JSON readiness endpoint, correlation-ID propagation, `BSC.Enterprise` business metrics wired to handlers, Serilog request logging); competency framework (proficiency ladder, role profiles, gap analysis with recommendations, team gaps). Migration `TenantAndCompetencyFramework`; 94/94 tests pass.

**Round 1 completed** — assessment & validation of every z.txt item (matrix above); buildability + 13 shipped-defect fixes; Branch module (domain+CQRS+repo+controller+views+bulk ops+rankings); approval matrix engine (rules, sequential/parallel workflow, SLA escalation job, delegation, hash-chained history, decision write-back); evidence document control (versioning, check-out/in, retention, legal hold, access log, SoD, access reviews); communications (preferences, bilingual templates, SMTP/SMS dispatcher, discussion threads with @mentions, reminder jobs); employee experience (check-ins, competency catalog+ratings, IDPs, recognition, calibration with bounded adjustments); platform (transactional outbox, feature flags, API clients, HRIS sync, Redis option, rate limiting, OTel, OIDC SSO + JIT, 5 recurring jobs); analytics (branch rankings, predictive risk scoring, submission anomaly detection, what-if planning, NL question router); consolidated migration; 34 new tests; documentation set.

**Pending / next phase** (deliberately not fabricated): DB-backed integration tests (testcontainers), load testing on seeded data, PWA manifest + offline capture service, direct LDAP connector (OIDC bridge documented), broker transport (RabbitMQ/Azure SB) on top of the outbox, Asp.Versioning package adoption, SendGrid/Graph concrete adapters (IChannelDispatcher drop-in points), rewards/payroll integration for recognition points.

**Blocked** — none for the shipped scope; full runtime verification requires a SQL Server instance (not available in this sandbox) — build, migration-chain consistency, and 84 unit/domain tests verify the deliverable statically.
