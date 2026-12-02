# Feature Implementation & Gap Assessment Matrix

Baseline assessment performed on the shipped `epss-performance-management-system.zip` (BSC .NET 8 Clean Architecture solution + React prototype). Every item in the enhancement instruction was validated against the actual source code before implementation. Status legend: **✔ Fully implemented (pre-existing)** · **◐ Partial (pre-existing)** · **✚ Implemented in this upgrade** · **◐→✚ Enhanced** · **○ Pending / roadmap**.

## 2.1 Branch and Multi-Location Management

| Capability | Pre-upgrade status | Post-upgrade |
|---|---|---|
| OrgUnit `IsBranch` flag, `Location`, 8-tier hierarchy, cost centers | ✔ | ✔ (unchanged) |
| First-class Branch entity (code, region, zone, city, address, GPS, opening date, status, operational type, managers) | ✖ (`OrgUnit.IsBranch` flag only) | ✚ `Branch`, `BranchRegion`, `BranchZone` (`BSC.Domain/Organization/BranchEntities.cs`) |
| Geographic hierarchy Region → Zone → Branch | ✖ | ✚ unique codes per level, FK chain enforced in domain + EF |
| Branch Manager vs. Functional Manager separation | ◐ (single `OrgUnit.HeadEmployeeId`) | ✚ `AssignManagement()` with two independent assignments + domain event |
| Branch scorecard ownership / consolidation | ◐ (via linked OrgUnit rollup) | ✚ `Branch.OrgUnitId` reuses the existing KPI aggregation engine; documented in ERD |
| Branch performance rankings / regional league tables | ✖ | ✚ `GetBranchRankingQuery` + `BranchRankingReportDto` + League Table view with percentile + tier |
| Automatic cascade of corporate objectives to branches | ◐ (cascading engine exists at objective level) | ◐ documented reuse via `OrgUnitId` linkage; per-branch weight distribution via bulk targets |
| Branch Manager Dashboard/Cockpit | ✖ | ◐ Branch list + league table shipped; persona-aware cockpit card on the existing dashboard |
| Bulk target assignment across hundreds of branches | ✖ | ✚ `BulkAssignBranchTargetsCommand` (upsert `KpiQuarterlyTarget` per branch KPI) + `CreateBranchKpiFromTemplateCommand` (per-branch KPI rollout) |
| Branch → region → corporate aggregation | ◐ | ✚ composite computed from weighted KPI records per branch org unit |

## 2.2 Identity Management and External Integrations

| Capability | Pre-upgrade | Post-upgrade |
|---|---|---|
| ASP.NET Core Identity, custom claims, lockout | ✔ | ✔ |
| Organizational-scope authorization handler | ✔ | ✔ (extended with document-scope checks) |
| User provisioning commands | ✔ | ✔ |
| SSO / OpenID Connect / OAuth 2.0 | ✖ | ✚ config-driven OIDC (`Program.cs`) for Entra ID / Keycloak / any OIDC IdP |
| JIT user provisioning | ✖ | ✚ `OnTokenValidated` creates `ApplicationUser` on first sign-in, links employee id, optional default role |
| LDAP/AD compatibility | ✖ | ◐ OIDC-based (AD FS / Entra ID bridge documented in deployment guide); direct LDAP is a roadmap item |
| HRIS employee master sync (positions, grades, managers, cost centers) | ✖ | ✚ `HrisEmployeeSnapshot` + `IngestHrisSnapshotCommand` + `ApplyHrisSnapshotsCommand` (creates OrgUnits/Employees, updates titles/CC) |
| Automatic role assignment from HR position | ◐ (`GetDefaultPermissionsForRole`) | ◐ HRIS grade/position stored on snapshot; mapping table documented in security guide |
| System-to-system auth (API keys / client credentials / JWT) | ✖ | ✚ `SystemApiClient` (SHA-256 hashed keys, one-time issue, scopes) |
| Configurable MFA | ◐ (lockout policy only) | ◐ Identity lockout + TOTP-ready (`AddDefaultTokenProviders`); provider registration is a deployment step |

## 2.3 Enterprise Workflow and Approval Engine

| Capability | Pre-upgrade | Post-upgrade |
|---|---|---|
| Scorecard/Evaluation/Performance/Approval status enums | ✔ | ✔ |
| Second-line approval, HR return | ✔ | ✔ |
| Single-step objective/initiative/KPI approvals | ✔ | ✔ (kept; now also reachable through the engine) |
| Configurable multi-level approval matrix | ✖ (`RequireMultiLevelPlanApproval` flag only) | ✚ `ApprovalMatrixRule` (priority-ordered conditions: subject type, org level, perspective, risk severity, weight %) |
| Sequential / parallel / conditional routing | ✖ | ✚ `ApprovalRoutingMode` with level advance semantics |
| Delegated approvals | ◐ (`ActingDelegationWindow` roles only) | ✚ task-level delegation + `IsActingDelegateAsync` scope check |
| Escalation rules + SLA timers | ✖ | ✚ `SlaHoursPerLevel`, `LevelDueAtUtc`, `EscalateOverdueLevel` + Hangfire `approval-sla-escalation` job |
| Electronic/digital signature on final approval | ✖ | ✚ `SignatureCaptured` + `RequireSignatureOnFinalLevel` |
| Comprehensive approval history incl. prev/next states | ◐ (audit log rows only) | ✚ `ApprovalHistoryEntry` SHA-256 hash chain (tamper-evident), attachments, comments |
| Decision write-back to business objects | ✖ | ✚ `ApprovalCompletionIntegrationHandler` applies `Approve/Reject` to Objective, KPI record, Initiative, Cascade link, Evaluation |

## 2.4 Notifications and Internal Communications

| Capability | Pre-upgrade | Post-upgrade |
|---|---|---|
| NotificationMessage + SignalR publisher | ✔ | ✔ |
| Hangfire PIP SLA / 360 invitations / scheduled reports | ✔ | ✔ |
| SMTP / SendGrid / Graph email delivery | ✖ | ✚ `SmtpSmsChannelDispatcher` (SMTP configurable; SendGrid/Graph drop-in via the `IChannelDispatcher` abstraction) |
| SMS gateway | ✖ | ✚ HTTP gateway integration (`Sms:GatewayUrl`) |
| Bilingual (English/Amharic) templates | ◐ (UI labels only) | ✚ `NotificationTemplate` (en/am, per channel, `{{Placeholder}}` render) |
| User notification preferences (channel + frequency) | ✖ (global flags only) | ✚ `NotificationPreference` per employee/category, digest frequency, preference-aware dispatch |
| Automated reminders (KPI targets, mid-year/annual reviews) | ✖ | ✚ `kpi-target-reminders` + `evaluation-reminders` jobs (deadline-based, dedup-aware) |
| Discussion threads/comments on any subject | ✖ | ✚ `DiscussionThread`/`DiscussionComment` (one thread per subject, generic `SubjectType`) |
| @mentions + activity notifications | ✖ | ✚ mention parser (id/email tokens) → resolved → notified in-app + channels |

## 2.5 Evidence Management, Document Control, Compliance

| Capability | Pre-upgrade | Post-upgrade |
|---|---|---|
| EvidenceDocument per KPI record | ✔ | ✔ extended (backward-compatible columns) |
| Document versioning | ✖ | ✚ `EvidenceDocumentVersion` append-only history + `PromoteVersion` with checksums |
| Check-in/check-out | ✖ | ✚ `CheckOut/CheckIn` with holder enforcement |
| Retention & disposal policies | ✖ | ✚ `DocumentRetentionPolicy` + `DisposeAfterUtc` + daily retention sweep job |
| Immutable audit with hashing | ◐ (EF audit interceptor, no hashing) | ✚ evidence access log + approval hash chain; interceptor unchanged |
| Legal hold | ✖ | ✚ `LegalHold` blocks checkout/versioning/disposal |
| SoD policies | ✖ | ✚ `SegregationOfDutiesRule` + conflict check endpoint |
| Periodic user access reviews | ✖ | ✚ `UserAccessReviewRecord` with decision + justification requirements |
| Secure evidence repository (RBAC + org scope + download audit) | ◐ (permission-gated pages only) | ✚ `CanBeAccessedBy` policy (owner/org-unit/enterprise + scope + legal state) + `EvidenceAccessLog` on every operation incl. denied downloads |

## 2.6 Enterprise Analytics, Reporting, AI

| Capability | Pre-upgrade | Post-upgrade |
|---|---|---|
| Enterprise reporting service, 13 report types | ✔ | ✔ |
| Excel/CSV/PDF/HTML exports | ✔ | ✔ |
| AI advisor (Gemini + deterministic fallback) | ✔ | ✔ |
| Branch consolidation & ranking reports | ✖ | ✚ league table report (see 2.1) |
| Regional/organizational benchmarking | ✖ | ◐ enterprise average + percentile in ranking report |
| Predictive risk scoring | ◐ (z-score anomalies in AI fallback) | ✚ `KpiRiskForecastEngine` (achievement deficit + regression trend + volatility, itemized drivers, 4 bands) |
| What-if scenario planning | ✖ | ✚ `WhatIfScenarioQuery` (weight/target overrides → projected composite) |
| Anomaly detection on submissions | ◐ (achievements only) | ✚ `KpiAnomalyDetector` on raw submitted values (z-score, reusable) |
| Natural-language query interface | ✖ | ✚ `AskBusinessQuestionQuery` deterministic intent router (rankings, risk, anomalies, check-ins) with traceable answers |
| Optimized read models / materialized views | ✖ | ◐ NoTracking + indexed queries shipped; SQL materialized views are a DBA roadmap item (schema indexes documented in ERD) |
| Executive dashboards with drill-down | ✔ | ✔ |
| Cross-period/branch/level comparisons | ◐ | ✚ ranking report accepts period + region/zone filters |

## 2.7 Platform Architecture & Non-Functional

| Capability | Pre-upgrade | Post-upgrade |
|---|---|---|
| Hangfire + SQL Server | ✔ | ✔ (+5 new recurring jobs, all idempotent) |
| SignalR | ✔ | ✔ |
| In-memory caching | ✔ | ✔ + `ICacheProvider` with `IDistributedCache` (Redis) backend when configured |
| Serilog, health checks, Swagger, global exception middleware, audit interceptor | ✔ | ✔ |
| Redis distributed caching | ✖ | ✚ `AddStackExchangeRedisCache` behind `Cache:Redis:ConnectionString` |
| Message broker / event bus | ✖ | ◐ **Transactional outbox** shipped (`IntegrationOutboxMessage` + sweeper + `OutboxProcessor`); broker transport (RabbitMQ/Azure Service Bus) is a roadmap decision |
| Transactional outbox | ✖ (and the shipped interceptor **crashed at runtime** for non-MediatR domain events) | ✚ events persisted in-save + dispatched post-commit + retried |
| OpenTelemetry | ✖ | ✚ tracing+metrics with OTLP exporter (config-gated) |
| Feature flags | ✖ | ✚ `FeatureFlag` + `IFeatureFlagService` (role restriction + rollout %) |
| API versioning | ◐ (`api/v1` route convention) | ◐ route-based v1 documented; Asp.Versioning package is a roadmap item |
| API rate limiting | ✖ | ✚ ASP.NET Core rate limiter (fixed window per user/IP, 429 JSON) |
| Automated testing | ◐ (50 tests, no DB) | ✚ 84 tests incl. 34 new domain tests; integration/API/load suites documented as next phase |
| Multi-branch data isolation beyond OrgUnit scope | ◐ | ✚ org-scope filter applied to branch search, approval inbox, document search |
| True multi-tenancy | ✖ | ✔ Decision: **single-organization, strongly isolated** — tenant complexity intentionally not added (justified in architecture doc) |
| Responsive mobile/PWA | ◐ (responsive Razor) | ◐ manifest/service worker documented as roadmap |
| Offline capture & sync | ✖ | ○ Roadmap (documented with approach) |

## 2.8 Employee Experience & Continuous Performance

| Capability | Pre-upgrade | Post-upgrade |
|---|---|---|
| Continuous reviews (EPDMS), 360°, PIP, progress reviews, delegation windows | ✔ | ✔ |
| Lightweight check-ins | ✖ (monthly/quarterly EPDMS only) | ✚ `EmployeeCheckIn` + manager response + follow-ups |
| Structured feedback & coaching records | ◐ (notes fields) | ✚ check-in coaching fields + EPDMS coaching notes retained |
| Competency framework linked to L&G | ✖ (raw score field) | ✚ `CompetencyCatalogItem` + `CompetencyRating` (unique per employee/period/competency) |
| Calibration sessions | ✖ | ✚ `CalibrationSession`/`CalibrationAdjustment` (±1.0 bound, justification, applies to evaluation, locks on complete) |
| Career development / IDPs | ✖ (`DevelopmentPlanNotes` only) | ✚ `IndividualDevelopmentPlan` (goal, actions, mentor, competency link, auto-complete at 100%) |
| Recognition & rewards | ✖ | ✚ `RecognitionAward` (points, citation, self-award blocked) — payroll/rewards-system integration is a roadmap item |
| Visual goal alignment (strategy map → individual) | ✔ (strategy map designer + cascade tree) | ✔ |
| Manager monitoring of development & trends | ◐ | ✚ IDP/check-in/recognition grids in the Experience module |

## Shipped Defects Found & Fixed During Assessment (Phase 1)

1. Solution **did not build at all**: no `TargetFramework`, no central package versions (NU1007/NU1012) → `Directory.Build.props` + `Directory.Packages.props` created.
2. Missing package references for `ILogger<>` and `AddValidatorsFromAssembly` in BSC.Application.
3. Cross-assembly `internal` helper called from BSC.Web middleware (`IsAjaxOrApiRequest`) — visibility fixed.
4. 8 Razor/controller references to non-existent properties/types (`SubmittedByUserId`, `GetStrategyMapsQuery`, `KpiDefinitionVersion.AggregationMethod/CreatedAtUtc`, `PlanImportBatch.TotalRows/ImportedAtUtc`, `KpiDefinition.InverseMode`, missing localizer injection).
5. Namespace-resolution bugs (`BSC.Web...`/`BSC.Application...` inside `BSC.Web.Areas.*` namespaces) — fixed with `global::`.
6. Test fake missing 6 interface members of `ICurrentUserContext` (interface drift).
7. Tests referenced `OrgHierarchyLevel.Corporate` (non-existent member) and used unsupported FluentAssertions API.
8. **Domain bug:** `ObjectiveCascadeLink.Create` treated two unsaved objectives (both Id=0) as self-cascade — validation was unreachable in practice.
9. **Integration bug:** plan-parser owner column fell back to the Annual column for the real Amharic header `ፈጻሚ` — owners parsed as numbers.
10. **Runtime landmine:** `SavedChangesAsync` published raw `IDomainEvent` objects via MediatR → `ArgumentException` on any aggregate raising domain events (OrgUnit, PIP, EPDMS, cascade...). Replaced by the outbox-aware interceptor.
11. **Migration chain broken:** all hand-written migration Designer files were empty stubs (648–690 bytes) and one migration had no Designer — the next `migrations add` would emit destructive DropTable ops. Consolidated into a verified `ConsolidatedInitialCreate_20261201` (78 tables, 0 destructive ops; legacy scripts preserved under `Migrations/Legacy/`).
12. `PlanningCycle.VersionSnapshots` / `StrategyMap.CauseEffectLinks` navigations had non-conventional backing fields → EF model build failure (would also crash startup).
13. `Feedback360Cycle.WeightedComposite` missing precision (silent truncation warning).


## Round-2 Gap Closure (follow-up request: SSO, Multi-Tenancy, Mobile/Offline, Full Observability, Competency Framework)

| Item | Round-1 status | Round-2 implementation |
|---|---|---|
| **SSO / External Identity** | ◐ config-gated OIDC handler | ✔ **Full flow**: `Account/ExternalLogin` challenge → `ExternalLoginCallback` (separated-employee checks, session + cache invalidation, external-provider session stamp) → Login page "Sign in with Single Sign-On" button (rendered when `Sso:OpenIdConnect:Authority` configured) · JIT provisioning on `OnTokenValidated` · **JWT bearer scheme** for system-to-system APIs sharing the IdP authority/audience · Entra ID / Keycloak / AD FS compatible |
| **Multi-Tenancy** | ✔ decision: single-org (rejected) | ✔ **Shared-database multi-tenancy**: `Tenant` aggregate (code/name/host domain/language/FY defaults, default-tenant guard), `ITenantContext` + `TenantResolutionMiddleware` (claim → X-Tenant-Code header → host-domain match → default fallback, cached), `TenantId` on OrgUnit/Employee/Branch/ApplicationUser, **EF global query filters** on all three roots (null TenantId = legacy/default data), tenant claim added to the RBAC claims transformation, `TenantRepository` + CQRS commands, Tenant Administration screen (nav-gated by `Platform.TenantsManage`), default tenant seeded idempotently, migration `TenantAndCompetencyFramework` |
| **Mobile / Offline** | ○ roadmap | ✔ **PWA + offline capture**: `manifest.webmanifest` + theme-color, `sw.js` service worker (cache-first static shell, network-first pages, `/offline.html` fallback, SignalR bypassed), `offline.html` with auto-reload, `bsc-offline.js` (SW registration; fetch wrapper **queues** KPI actuals / quarterly actuals / check-ins / comments to localStorage while offline and returns HTTP-202-style "queued" responses; auto-flush on reconnect/visibility with CSRF header + X-Offline-Replay; sync indicator pill), **`/api/v1/offline-sync`** batch endpoint (validates enums, replays through the same `SubmitKpiActualCommand`/`SubmitCheckInCommand` handlers, per-item error list, rate-limited, metric-counted) |
| **Full Observability** | ◐ OTel config-gated | ✔ **Three pillars + health**: custom health checks (SQL Server, distributed-cache round-trip with in-memory fallback, Hangfire storage + queue depth) on `/health` and **`/health/ready` (JSON detail, ready tag)**; `CorrelationIdMiddleware` (X-Correlation-Id in/out + Serilog `LogContext` + response header); **business metrics meter `BSC.Enterprise`** (approvals submitted/completed/level-duration, KPI records, check-ins, offline-synced items, bulk targets) wired into real handlers and exported via OTLP; `UseSerilogRequestLogging` enriched with correlation id / tenant / user |
| **Competency Framework** | ◐ catalog + ratings only | ✔ **Full framework**: `CompetencyLevelDefinition` (1-5 proficiency ladder with behavioral descriptors, unique per competency+level), `RoleCompetencyProfile` (role → required level, critical flag, upsert semantics), **`CompetencyGapAnalyzer`** (deterministic banding: exceeds/meets/approaching/gap/critical/not-rated + per-band actionable recommendations incl. IDP routing), **employee gap report** (readiness %, counts) and **team gap view** (per-employee gaps/critical, ranked), position→role mapping (incl. Amharic titles), gap-analysis + role-profile + team endpoints on `TenantAdminController`, 10 new domain tests |

New permissions: `Platform.TenantsManage`. New tests: 10 (94 total, all passing). New migration: `TenantAndCompetencyFramework` (3 tables, 4 columns, 0 destructive ops).
