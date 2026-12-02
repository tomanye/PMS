using System.Text.Json;
using AutoMapper;
using BSC.Domain.ContinuousReview;
using BSC.Domain.Governance;
using BSC.Application.Analytics;
using BSC.Application.Governance;
using BSC.Domain.Organization;
using BSC.Domain.Scorecard;
using BSC.Shared;
using FluentAssertions;
using Xunit;

namespace BSC.Tests;

/// <summary>Domain tests for the enterprise enhancement modules added in the gap-analysis upgrade.</summary>
public sealed class EnterpriseModulesDomainTests
{
    // ---------------------------------------------------------------- Branches

    [Fact]
    public void Branch_Create_ValidatesGpsRangeAndCode()
    {
        var ok = Branch.Create("ADD-001", "Piassa Branch", null, 1, null, BranchOperationalType.FullService,
            "00001234", null, "Addis Ababa", "Piassa Rd", 9.03m, 38.74m, new DateOnly(2020, 1, 1), null, null, null, "00001001");
        ok.IsSuccess.Should().BeTrue();
        ok.Value!.BranchCode.Should().Be("ADD-001");
        ok.Value!.BranchManagerEmployeeId.Should().Be("00001234");

        var badLat = Branch.Create("ADD-002", "X", null, 1, null, BranchOperationalType.FullService,
            null, null, "City", null, 99m, 38m, null, null, null, null, "00001001");
        badLat.IsFailure.Should().BeTrue();

        var lonOnly = Branch.Create("ADD-003", "X", null, 1, null, BranchOperationalType.FullService,
            null, null, "City", null, null, 38m, null, null, null, null, "00001001");
        lonOnly.Error.Should().Contain("together");
    }

    [Fact]
    public void Branch_CannotActivateBeforeOpeningDate_AndPermanentCloseIsFinal()
    {
        var branch = Branch.Create("ADD-010", "Test", null, 1, null, BranchOperationalType.MicroBranch,
            null, null, "City", null, null, null, null, null, null, null, "00001001").Value!;
        branch.ChangeStatus(BranchStatus.Active, "00001001").IsFailure.Should().BeTrue();

        var withDate = Branch.Create("ADD-011", "Test2", null, 1, null, BranchOperationalType.MicroBranch,
            null, null, "City", null, null, null, new DateOnly(2025, 1, 1), null, null, null, "00001001").Value!;
        withDate.ChangeStatus(BranchStatus.Active, "00001001").IsSuccess.Should().BeTrue();
        withDate.ChangeStatus(BranchStatus.PermanentlyClosed, "00001001").IsSuccess.Should().BeTrue();
        withDate.ChangeStatus(BranchStatus.Active, "00001001").IsFailure.Should().BeTrue();
    }

    [Fact]
    public void Branch_SeparatesBranchManagerFromFunctionalManager()
    {
        var branch = Branch.Create("ADD-020", "Mgmt", null, 1, null, BranchOperationalType.FullService,
            "00001234", "00005678", "City", null, null, null, new DateOnly(2024, 1, 1), null, null, null, "00001001").Value!;
        branch.BranchManagerEmployeeId.Should().Be("00001234");
        branch.FunctionalManagerEmployeeId.Should().Be("00005678");

        var reassign = branch.AssignManagement("00009999", null, "00001001");
        reassign.IsSuccess.Should().BeTrue();
        branch.BranchManagerEmployeeId.Should().Be("00009999");
        branch.FunctionalManagerEmployeeId.Should().BeNull();
    }

    [Fact]
    public void RegionZone_BranchHierarchy_IsEnforced()
    {
        var region = BranchRegion.Create("R-ADD", "Addis Region", "አዲስ", null, null, "00001001").Value!;
        region.Code.Should().Be("R-ADD");
        var zone = BranchZone.Create(1, "Z-C1", "Central Zone", null, null, "00001001").Value!; // region.Id=0 until persisted
        zone.RegionId.Should().Be(1);
        var missingRegion = BranchZone.Create(0, "Z-X", "Bad", null, null, "00001001");
        missingRegion.IsFailure.Should().BeTrue();
    }

    // ---------------------------------------------------------------- Approval engine

    private static ApprovalMatrixRule Rule(
        string name = "High-risk rule", int priority = 1, ApprovalSubjectType? subject = null,
        int levels = 2, ApprovalRoutingMode mode = ApprovalRoutingMode.Sequential)
    {
        var roles = string.Join(',', Enumerable.Range(0, Math.Max(levels, 1)).Select(i =>
            i == 0 ? "Corporate_HR" : i == 1 ? "Director" : $"Level{i}Approver"));
        return ApprovalMatrixRule.Create(name, priority, subject, null, null, RiskSeverity.High, null,
            levels, mode, roles, null, 48, "Corporate_HR", false, "00001001").Value!;
    }

    [Fact]
    public void ApprovalMatrixResolver_PicksHighestPriorityMatchingRule()
    {
        var generic = Rule("generic", priority: 10, subject: null, levels: 1);
        var kpi = Rule("kpi-specific", priority: 1, subject: ApprovalSubjectType.KpiPerformanceRecord, levels: 3);
        var inactive = Rule("inactive", priority: 0, subject: ApprovalSubjectType.KpiPerformanceRecord, levels: 5);
        inactive.Deactivate("00001001");

        var plan = ApprovalMatrixResolver.Resolve([inactive, generic, kpi],
            ApprovalSubjectType.KpiPerformanceRecord, null, null, RiskSeverity.High, null, PmsRoles.CorporateHr);
        plan.TotalLevels.Should().Be(3);
        plan.RoleLevels.Should().HaveCount(3);
        plan.ResolvedFromRuleName.Should().Be("kpi-specific");

        var fallback = ApprovalMatrixResolver.Resolve([inactive], ApprovalSubjectType.PipPlan, null, null, null, null, PmsRoles.CorporateHr);
        fallback.TotalLevels.Should().Be(1);
        fallback.RoleLevels[0].Should().Be(PmsRoles.CorporateHr);
    }

    [Fact]
    public void ApprovalRequest_SequentialWorkflow_AdvancesLevelByLevel()
    {
        var request = ApprovalRequest.Start(ApprovalSubjectType.StrategicObjective, 42, "Grow ROE", 1,
            "00001002", 2, ApprovalRoutingMode.Sequential, "Approvals.Act", 24, DateTime.UtcNow).Value!;
        var l1 = ApprovalTask.PendingTask(request.Id, 1, "Corporate_HR", null, DateTime.UtcNow.AddHours(24));
        var l2 = ApprovalTask.PendingTask(request.Id, 2, "Director", null, null);
        request.AttachTask(l1);
        request.AttachTask(l2);

        request.RecordTaskOutcome(l1, approved: true, "00001003", "ok", null, DateTime.UtcNow).IsSuccess.Should().BeTrue();
        request.CurrentLevel.Should().Be(2);
        request.Status.Should().Be(ApprovalRequestStatus.Pending);

        request.RecordTaskOutcome(l2, approved: true, "00001004", null, null, DateTime.UtcNow).IsSuccess.Should().BeTrue();
        request.Status.Should().Be(ApprovalRequestStatus.Approved);
        request.FinalDecisionBy.Should().Be("00001004");
        request.DomainEvents.OfType<ApprovalRequestCompletedDomainEvent>().Should().ContainSingle();
    }

    [Fact]
    public void ApprovalRequest_ParallelRouting_WaitsForAllApproversAtLevel()
    {
        var request = ApprovalRequest.Start(ApprovalSubjectType.PerformanceEvaluation, 7, "Eval", null,
            "00001002", 1, ApprovalRoutingMode.Parallel, "Approvals.Act", 24, DateTime.UtcNow).Value!;
        var t1 = ApprovalTask.PendingTask(request.Id, 1, "Corporate_HR", "00001003", DateTime.UtcNow.AddHours(24));
        var t2 = ApprovalTask.PendingTask(request.Id, 1, "Director", "00001004", DateTime.UtcNow.AddHours(24));
        request.AttachTask(t1);
        request.AttachTask(t2);

        request.RecordTaskOutcome(t1, approved: true, "00001003", null, null, DateTime.UtcNow).IsSuccess.Should().BeTrue();
        request.Status.Should().Be(ApprovalRequestStatus.Pending); // waiting for the second approver
        request.RecordTaskOutcome(t2, approved: true, "00001004", null, null, DateTime.UtcNow).IsSuccess.Should().BeTrue();
        request.Status.Should().Be(ApprovalRequestStatus.Approved);
    }

    [Fact]
    public void ApprovalRequest_Rejection_SkipsRemainingTasksAndRaisesCompletedEvent()
    {
        var request = ApprovalRequest.Start(ApprovalSubjectType.PipPlan, 3, "PIP", null,
            "00001002", 2, ApprovalRoutingMode.Sequential, "Approvals.Act", 24, DateTime.UtcNow).Value!;
        var l1 = ApprovalTask.PendingTask(request.Id, 1, "Corporate_HR", null, DateTime.UtcNow.AddHours(24));
        var l2 = ApprovalTask.PendingTask(request.Id, 2, "Director", null, null);
        request.AttachTask(l1);
        request.AttachTask(l2);

        request.RecordTaskOutcome(l1, approved: false, "00001003", "insufficient evidence", null, DateTime.UtcNow).IsSuccess.Should().BeTrue();
        request.Status.Should().Be(ApprovalRequestStatus.Rejected);
        l2.Status.Should().Be(ApprovalTaskStatus.Skipped);
        request.DomainEvents.OfType<ApprovalRequestCompletedDomainEvent>().Single().FinalStatus
            .Should().Be(ApprovalRequestStatus.Rejected);
    }

    [Fact]
    public void ApprovalRequest_Escalation_RequiresSlaBreach()
    {
        var request = ApprovalRequest.Start(ApprovalSubjectType.Generic, 1, "X", null,
            "00001002", 1, ApprovalRoutingMode.Sequential, "Approvals.Act", 24, DateTime.UtcNow).Value!;
        var task = ApprovalTask.PendingTask(request.Id, 1, "Corporate_HR", "00001003", DateTime.UtcNow.AddHours(24));
        request.AttachTask(task);

        // Not overdue yet
        request.EscalateOverdueLevel("00001005", "manual", "00001001", DateTime.UtcNow).IsFailure.Should().BeTrue();

        var overdue = ApprovalRequest.Start(ApprovalSubjectType.Generic, 2, "Y", null,
            "00001002", 1, ApprovalRoutingMode.Sequential, "Approvals.Act", 24, DateTime.UtcNow.AddHours(-48)).Value!;
        var overdueTask = ApprovalTask.PendingTask(overdue.Id, 1, "Corporate_HR", "00001003", DateTime.UtcNow.AddHours(-24));
        overdue.AttachTask(overdueTask);
        var escalate = overdue.EscalateOverdueLevel("00001005", "SLA breach", "00001001", DateTime.UtcNow);
        escalate.IsSuccess.Should().BeTrue();
        overdue.Status.Should().Be(ApprovalRequestStatus.Escalated);
        overdueTask.Status.Should().Be(ApprovalTaskStatus.Escalated);
        overdueTask.AssigneeEmployeeId.Should().Be("00001005");
        overdueTask.DelegatedFromEmployeeId.Should().Be("00001003");
        overdue.DomainEvents.OfType<ApprovalTaskEscalatedDomainEvent>().Should().ContainSingle();
    }

    [Fact]
    public void ApprovalTask_CanBeDelegatedOnce()
    {
        var task = ApprovalTask.PendingTask(1, 1, "Corporate_HR", "00001003", DateTime.UtcNow.AddHours(24));
        task.DelegateTo("00001004", "00001003").IsSuccess.Should().BeTrue();
        task.Status.Should().Be(ApprovalTaskStatus.Delegated);
        task.AssigneeEmployeeId.Should().Be("00001004");
        task.DelegatedFromEmployeeId.Should().Be("00001003");
        task.DelegateTo("00001005", "00001004").IsFailure.Should().BeTrue();
    }

    [Fact]
    public void ApprovalHistory_BuildsTamperEvidentHashChain()
    {
        var e1 = ApprovalHistoryEntry.Append(1, 1, "00001003", "Approved", "Pending", "Pending", 1, "ok", null, null, DateTime.UtcNow);
        var e2 = ApprovalHistoryEntry.Append(1, 2, "00001004", "Approved", "Pending", "Approved", 2, null, null, e1.PayloadSha256, DateTime.UtcNow.AddMinutes(5));
        e1.PreviousEntrySha256.Should().BeNull();
        e2.PreviousEntrySha256.Should().Be(e1.PayloadSha256);
        e2.PayloadSha256.Should().NotBe(e1.PayloadSha256);

        // Tampering with the recorded payload changes the hash
        var tampered = ApprovalHistoryEntry.Append(1, 2, "00001004", "Approved", "Pending", "Approved", 2, "MUTATED", null, e1.PayloadSha256, DateTime.UtcNow.AddMinutes(5));
        tampered.PayloadSha256.Should().NotBe(e2.PayloadSha256);
    }

    [Fact]
    public void ApprovalMatrixRule_SequentialMode_RequiresOneRolePerLevel()
    {
        var ok = ApprovalMatrixRule.Create("r", 1, null, null, null, null, null, 2, ApprovalRoutingMode.Sequential, "A,B", null, 24, null, false, "00001001");
        ok.IsSuccess.Should().BeTrue();
        var bad = ApprovalMatrixRule.Create("r", 1, null, null, null, null, null, 3, ApprovalRoutingMode.Sequential, "A,B", null, 24, null, false, "00001001");
        bad.Error.Should().Contain("one approver role per level");
    }

    // ---------------------------------------------------------------- Document control

    private static EvidenceDocument ControlledDoc() =>
        EvidenceDocument.AttachDocument(1, "evidence.pdf", "application/pdf", "/store/evidence.pdf",
            1024, "00001002", EvidenceAccessLevel.OrgUnit, "Bank statement", "abc123", "00001002").Value!;

    [Fact]
    public void EvidenceDocument_CheckOutCheckIn_Lifecycle()
    {
        var doc = ControlledDoc();
        doc.CheckOut("00001002", DateTime.UtcNow).IsSuccess.Should().BeTrue();
        doc.DocumentStatus.Should().Be(EvidenceDocumentStatus.CheckedOut);
        doc.CheckOut("00001003", DateTime.UtcNow).IsFailure.Should().BeTrue(); // already checked out
        doc.CheckIn("00001003", "00001003").IsFailure.Should().BeTrue();       // not the holder
        doc.CheckIn("00001002", "00001002").IsSuccess.Should().BeTrue();
        doc.DocumentStatus.Should().Be(EvidenceDocumentStatus.CheckedIn);
    }

    [Fact]
    public void EvidenceDocument_Versioning_IncrementsAndSupersedes()
    {
        var doc = ControlledDoc();
        var version1 = EvidenceDocumentVersion.Append(doc.Id, 1, doc.FileName, doc.ContentType, doc.StoragePath,
            doc.FileSizeBytes, "abc123", "00001002", "initial", true, DateTime.UtcNow);
        doc.PromoteVersion("def456", "00001002").IsSuccess.Should().BeTrue();
        doc.VersionNumber.Should().Be(2);
        doc.ChecksumSha256.Should().Be("def456");
        version1.MarkSuperseded("00001002");
        version1.IsCurrent.Should().BeFalse();
    }

    [Fact]
    public void EvidenceDocument_LegalHold_BlocksCheckOutAndDisposal()
    {
        var doc = ControlledDoc();
        doc.ApplyLegalHold(true, "00001001").IsSuccess.Should().BeTrue();
        doc.DocumentStatus.Should().Be(EvidenceDocumentStatus.OnHold);
        doc.CheckOut("00001002", DateTime.UtcNow).Error.Should().Contain("legal hold");
        doc.MarkDisposed("00001001").Error.Should().Contain("Legal hold");
        doc.ApplyLegalHold(false, "00001001").IsSuccess.Should().BeTrue();
        doc.MarkDisposed("00001001").IsSuccess.Should().BeTrue();
        doc.DocumentStatus.Should().Be(EvidenceDocumentStatus.Disposed);
    }

    [Fact]
    public void EvidenceDocument_AccessLevels_EnforceScoping()
    {
        var ownerOnly = EvidenceDocument.AttachDocument(1, "a.pdf", "application/pdf", "/a", 10,
            "00001002", EvidenceAccessLevel.OwnerOnly, null, null, "00001002").Value!;
        ownerOnly.CanBeAccessedBy("00001002", _ => true, isEnterpriseReader: false).Should().BeTrue();
        ownerOnly.CanBeAccessedBy("00009999", _ => true, isEnterpriseReader: false).Should().BeFalse();

        var orgUnit = EvidenceDocument.AttachDocument(2, "b.pdf", "application/pdf", "/b", 10,
            "00001002", EvidenceAccessLevel.OrgUnit, null, null, "00001002").Value!;
        orgUnit.CanBeAccessedBy("00009999", _ => true, isEnterpriseReader: false).Should().BeTrue();
        orgUnit.CanBeAccessedBy("00009999", _ => false, isEnterpriseReader: false).Should().BeFalse();

        var enterprise = EvidenceDocument.AttachDocument(3, "c.pdf", "application/pdf", "/c", 10,
            "00001002", EvidenceAccessLevel.Enterprise, null, null, "00001002").Value!;
        enterprise.CanBeAccessedBy("00009999", _ => false, isEnterpriseReader: false).Should().BeTrue();
    }

    [Fact]
    public void EvidenceDocument_DisposedDocuments_AreHiddenUnlessLegalHold()
    {
        var doc = ControlledDoc();
        doc.MarkDisposed("00001001").IsSuccess.Should().BeTrue();
        doc.CanBeAccessedBy("00001002", _ => true, false).Should().BeFalse();
        doc.ApplyLegalHold(true, "00001001").IsFailure.Should().BeTrue(); // disposed cannot be put on hold
    }

    [Fact]
    public void SegregationOfDutiesRule_DetectsConflictingPermissionSets()
    {
        var rule = SegregationOfDutiesRule.Create("KpiTracking.Create", "KpiTracking.Approve", SoDConflictSeverity.Blocking,
            "Submitter cannot approve own KPI records", "00001001").Value!;
        rule.ConflictsWith(["Kpis.Read", "KpiTracking.Create", "KpiTracking.Approve"]).Should().BeTrue();
        rule.ConflictsWith(["Kpis.Read", "KpiTracking.Create"]).Should().BeFalse();
        var selfConflict = SegregationOfDutiesRule.Create("Kpis.Read", "Kpis.Read", SoDConflictSeverity.Advisory, null, "00001001");
        selfConflict.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void DocumentRetentionPolicy_ComputesDisposeDate()
    {
        var policy = DocumentRetentionPolicy.Create("Tax evidence", "Bank statement", 84, "Review", true, "00001001").Value!;
        policy.ComputeDisposeAfterUtc(new DateTime(2026, 1, 1)).Should().Be(new DateTime(2033, 1, 1));
        var badAction = DocumentRetentionPolicy.Create("p", null, 12, "Burn", false, "00001001");
        badAction.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void UserAccessReview_RequiresJustificationForRevocation()
    {
        var review = UserAccessReviewRecord.Create("Q3-Certification", "00009999", "Test User", "All permissions", "Manager", "00001001").Value!;
        review.RecordDecision(AccessReviewDecision.Confirmed, "00001001", null).IsSuccess.Should().BeTrue();
        var review2 = UserAccessReviewRecord.Create("Q3-Certification", "00009998", "Test User", "All permissions", "Manager", "00001001").Value!;
        review2.RecordDecision(AccessReviewDecision.Revoked, "00001001", null).IsFailure.Should().BeTrue();
        review2.RecordDecision(AccessReviewDecision.Revoked, "00001001", "Separated employee").IsSuccess.Should().BeTrue();
    }

    // ---------------------------------------------------------------- Communications

    [Fact]
    public void NotificationTemplate_RendersBilingualPlaceholders()
    {
        var template = NotificationTemplate.Create("ApprovalDue", "am", NotificationChannel.Email,
            "{{SubjectType}} ይጠበቅብዎታል", "ደረጃ {{Level}}/{{Total}} — {{SubjectLabel}}", "00001001").Value!;
        var rendered = NotificationTemplate.Render(template.Body, new Dictionary<string, string>
        {
            ["SubjectType"] = "ግምገማ", ["Level"] = "1", ["Total"] = "2", ["SubjectLabel"] = "ዓመታዊ ግምገማ"
        });
        rendered.Should().Be("ደረጃ 1/2 — ዓመታዊ ግምገማ");
        rendered.Should().NotContain("{{");
        var badLanguage = NotificationTemplate.Create("k", "fr", NotificationChannel.InApp, "s", "b", "00001001");
        badLanguage.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void NotificationPreference_AllowsConfiguredChannelsOnly()
    {
        var pref = NotificationPreference.Create("00001002", "Approvals", true, false, true, NotificationDigestFrequency.Daily).Value!;
        pref.AllowsChannel(NotificationChannel.InApp).Should().BeTrue();
        pref.AllowsChannel(NotificationChannel.Email).Should().BeFalse();
        pref.AllowsChannel(NotificationChannel.Sms).Should().BeTrue();
    }

    [Fact]
    public void DiscussionThread_ExtractsMentionsAndLocks()
    {
        var thread = DiscussionThread.Start("KpiDefinition", 5, 1, "KPI discussion", "00001002").Value!;
        thread.AddComment("00001002", "Please review @00001003 and @finance.team, target is 92%", DateTime.UtcNow).IsSuccess.Should().BeTrue();
        var comments = thread.Comments.ToList();
        comments.Should().HaveCount(1);
        comments[0].MentionsCsv.Should().Contain("00001003");
        comments[0].MentionsCsv.Should().Contain("finance.team");

        thread.Lock("00001001");
        thread.AddComment("00001002", "after lock", DateTime.UtcNow).Error.Should().Contain("locked");
        thread.AddComment("00001002", new string('x', 4001), DateTime.UtcNow).IsFailure.Should().BeTrue();
    }

    // ---------------------------------------------------------------- Employee experience

    [Fact]
    public void EmployeeCheckIn_ManagerResponse_FollowUpsAndClose()
    {
        var checkIn = EmployeeCheckIn.Create("00001002", "00001003", 1, new DateOnly(2026, 11, 30), "2019-07",
            CheckInMood.NeedsSupport, "Closed 3 loans", "System access delayed", "Need IT ticket", "00001002").Value!;
        checkIn.Respond("00001004", "Wrong manager", "00001004").IsFailure.Should().BeTrue();
        checkIn.Respond("00001003", "IT ticket escalated", "00001003").IsSuccess.Should().BeTrue();
        checkIn.CheckInStatus.Should().Be(CheckInStatus.Responded);
        checkIn.AddFollowUp("00001003", "Provision ERP access", new DateOnly(2026, 12, 5), "00001003").IsSuccess.Should().BeTrue();
        checkIn.Close("00001003").IsSuccess.Should().BeTrue();
        checkIn.AddFollowUp("00001003", "Late follow-up", null, "00001003").IsFailure.Should().BeTrue();
    }

    [Fact]
    public void IndividualDevelopmentPlan_CompletesAt100Percent()
    {
        var plan = IndividualDevelopmentPlan.Create("00001002", null, "00001003", null, "2019 EC",
            "Advance to senior analyst", "Complete credit certification", new DateOnly(2027, 1, 1), "00001001").Value!;
        plan.PlanStatus.Should().Be(IndividualDevelopmentPlanStatus.Draft);
        plan.Activate("00001001").IsSuccess.Should().BeTrue();
        plan.UpdateProgress(50m, "Halfway", "00001001").IsSuccess.Should().BeTrue();
        plan.PlanStatus.Should().Be(IndividualDevelopmentPlanStatus.Active);
        plan.UpdateProgress(100m, null, "00001001").IsSuccess.Should().BeTrue();
        plan.PlanStatus.Should().Be(IndividualDevelopmentPlanStatus.Completed);
        plan.CompletedAtUtc.Should().NotBeNull();
        plan.Cancel("00001001", "no").IsFailure.Should().BeTrue();
    }

    [Fact]
    public void CalibrationSession_AdjustmentsAreBoundedAndJustified()
    {
        var session = CalibrationSession.Create("Q2 calibration", 1, 1, "00001001", DateTime.UtcNow, "00001001").Value!;
        session.Start("00001001").IsSuccess.Should().BeTrue();
        session.AddAdjustment(10, 3.0m, 4.0m, "Peer distribution skewed low", "00001001").IsSuccess.Should().BeTrue();
        session.AddAdjustment(11, 3.0m, 4.5m, "too large", "00001001").Error.Should().Contain("may not move a score by more than");
        session.AddAdjustment(12, 3.0m, 3.5m, "", "00001001").IsFailure.Should().BeTrue();
        session.Complete("00001001", null).IsSuccess.Should().BeTrue();
        session.AddAdjustment(13, 3.0m, 3.5m, "late", "00001001").IsFailure.Should().BeTrue();
    }

    [Fact]
    public void RecognitionAward_PreventsSelfAward()
    {
        var ok = RecognitionAward.Create("00001002", "00001003", RecognitionAwardType.Teamwork, 50, "Outstanding support");
        ok.IsSuccess.Should().BeTrue();
        var self = RecognitionAward.Create("00001002", "00001002", RecognitionAwardType.Teamwork, 50, "Self");
        self.Error.Should().Contain("cannot award recognition to themselves");
    }

    [Fact]
    public void CompetencyRating_BoundedToScale()
    {
        var ok = CompetencyRating.Create("00001002", 1, 1, 4.5m, "00001003", null);
        ok.IsSuccess.Should().BeTrue();
        var over = CompetencyRating.Create("00001002", 1, 1, 5.5m, "00001003", null);
        over.IsFailure.Should().BeTrue();
    }

    // ---------------------------------------------------------------- Platform

    [Fact]
    public void FeatureFlag_RoleRestrictionAndRollout()
    {
        var flag = FeatureFlag.Create("BranchRankings", "League tables", true, 100, null, "00001001").Value!;
        flag.IsEnabledFor(null, true).Should().BeTrue();
        flag.Update("d", true, 0, "Branch_Manager", "00001001").IsSuccess.Should().BeTrue();
        flag.IsEnabledFor("Branch_Manager", false).Should().BeTrue();
        flag.IsEnabledFor("Manager", false).Should().BeFalse();
        var badRollout = FeatureFlag.Create("x", null, true, 150, null, "00001001");
        badRollout.IsFailure.Should().BeTrue();
    }

    [Fact]
    public void IntegrationOutboxMessage_RetryBackoffAndCompletion()
    {
        var message = IntegrationOutboxMessage.Enqueue("TestEvent", "{}", null, DateTime.UtcNow);
        message.IsPending.Should().BeTrue();
        message.RecordFailure("boom", DateTime.UtcNow);
        message.RetryCount.Should().Be(1);
        // Retry is deferred by exponential backoff (5s after first failure)
        message.IsReadyForRetry(5, DateTime.UtcNow.AddSeconds(1)).Should().BeFalse();
        message.IsReadyForRetry(5, DateTime.UtcNow.AddSeconds(30)).Should().BeTrue();
        message.MarkProcessed(DateTime.UtcNow);
        message.IsPending.Should().BeFalse();
        var exhausted = IntegrationOutboxMessage.Enqueue("T", "{}", null, DateTime.UtcNow);
        exhausted.RecordFailure("a", DateTime.UtcNow);
        exhausted.RecordFailure("b", DateTime.UtcNow);
        exhausted.RecordFailure("c", DateTime.UtcNow);
        exhausted.IsReadyForRetry(3, DateTime.UtcNow.AddMinutes(10)).Should().BeFalse();
    }

    [Fact]
    public void SystemApiClient_StoresOnlyHashedKeys()
    {
        var issued = SystemApiClient.Issue("Reporting BI Tool", "reports.read", "00001001",
            () => new string('k', 32) + Guid.NewGuid().ToString("N"));
        issued.IsSuccess.Should().BeTrue();
        var (client, rawKey) = issued.Value!;
        client.ApiKeyPrefix.Should().Be(rawKey[..8]);
        client.ApiKeySha256.Should().NotContain(rawKey[..8]);
        client.MatchesKey(rawKey).Should().BeTrue();
        client.MatchesKey(rawKey[..^1] + "X").Should().BeFalse();
    }

    [Fact]
    public void HrisEmployeeSnapshot_RequiresCoreFields()
    {
        var ok = HrisEmployeeSnapshot.Create("HRIS", "00009901", "Abebe Kebede", "abebe@bsc.local", "Branch Manager",
            "BM1", "G7", "ADD-01", "00001001", "ADD01", "Permanent", null, "00001001");
        ok.IsSuccess.Should().BeTrue();
        var missing = HrisEmployeeSnapshot.Create("HRIS", "", "No Name", "x@y.local", "T", null, null, "ADD-01", null, "CC", null, null, "00001001");
        missing.IsFailure.Should().BeTrue();
    }

    // ---------------------------------------------------------------- Analytics

    [Fact]
    public void KpiRiskForecastEngine_ScoresDecliningVolatileKpiAsCritical()
    {
        var declining = new[]
        {
            (100L, 95m), (101L, 88m), (102L, 70m), (103L, 52m)
        };
        var forecast = KpiRiskForecastEngine.Forecast(1, "KPI-01", "Revenue growth", 5, declining);
        forecast.RiskBand.Should().Be(KpiRiskBand.Critical);
        forecast.LinearTrendPerPeriod.Should().BeLessThan(0);
        forecast.Drivers.Should().Contain(d => d.Contains("Declining trend"));
        forecast.RiskScore.Should().BeGreaterThan(60m);

        var stable = new[] { (100L, 100m), (101L, 98m), (102L, 102m) };
        var healthy = KpiRiskForecastEngine.Forecast(2, "KPI-02", "CSAT", 5, stable);
        healthy.RiskBand.Should().Be(KpiRiskBand.Healthy);
        healthy.PrimaryDriver.Should().Contain("Stable");

        var empty = KpiRiskForecastEngine.Forecast(3, "KPI-03", "New KPI", 5, []);
        empty.Observations.Should().Be(0);
    }

    [Fact]
    public void KpiAnomalyDetector_FlagsDeviationsBeyondThreshold()
    {
        var kpis = new Dictionary<long, KpiDefinition>();
        var records = new List<KpiPerformanceRecord>();
        for (int i = 0; i < 8; i++)
        {
            var record = KpiPerformanceRecord.SubmitActual(
                KpiDefinition.Create("K", "K", 1, 1, OrgHierarchyLevel.Branch, "%", KpiPolarity.HigherIsBetter,
                    InverseCalculationMode.RatioInverse, CycleFrequency.Quarterly, 10m, 0m, 100m).Value!,
                (long)(i + 1), 100m, i == 7 ? 500m : 100m, null, null, "00001002").Value!;
            records.Add(record);
        }
        var anomalies = KpiAnomalyDetector.Detect(records, kpis, 2.0m);
        anomalies.Should().NotBeEmpty();
        anomalies[0].Direction.Should().Be("Above expected");
        Math.Abs(anomalies[0].ZScore).Should().BeGreaterThan(2m);
    }
}
