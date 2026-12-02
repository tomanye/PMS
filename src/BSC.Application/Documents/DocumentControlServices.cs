using BSC.Application.Abstractions;
using BSC.Application.Governance;
using BSC.Domain.Scorecard;
using BSC.Shared;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BSC.Application.Documents;

public interface IDocumentControlRepository
{
    Task<PagedResult<EvidenceDocument>> SearchDocumentsAsync(ListQueryRequest query, long? kpiRecordId,
        EvidenceDocumentStatus? status, IReadOnlySet<long>? allowedOrgUnitIds, CancellationToken ct = default);
    Task<EvidenceDocument?> FindDocumentAsync(long id, CancellationToken ct = default);
    Task AddDocumentAsync(EvidenceDocument document, CancellationToken ct = default);
    Task AddVersionAsync(EvidenceDocumentVersion version, CancellationToken ct = default);
    Task<IReadOnlyList<EvidenceDocumentVersion>> ListVersionsAsync(long documentId, CancellationToken ct = default);
    Task<EvidenceDocumentVersion?> FindCurrentVersionAsync(long documentId, CancellationToken ct = default);
    Task AddAccessLogAsync(EvidenceAccessLog log, CancellationToken ct = default);
    Task<IReadOnlyList<EvidenceAccessLog>> ListAccessLogsAsync(long documentId, int take = 200, CancellationToken ct = default);

    Task<IReadOnlyList<DocumentRetentionPolicy>> ListRetentionPoliciesAsync(CancellationToken ct = default);
    Task<DocumentRetentionPolicy?> FindRetentionPolicyAsync(long id, CancellationToken ct = default);
    Task AddRetentionPolicyAsync(DocumentRetentionPolicy policy, CancellationToken ct = default);

    Task<IReadOnlyList<SegregationOfDutiesRule>> ListSoDRulesAsync(bool includeInactive = false, CancellationToken ct = default);
    Task<SegregationOfDutiesRule?> FindSoDRuleAsync(long id, CancellationToken ct = default);
    Task AddSoDRuleAsync(SegregationOfDutiesRule rule, CancellationToken ct = default);
    void RemoveSoDRule(SegregationOfDutiesRule rule);

    Task<IReadOnlyList<UserAccessReviewRecord>> ListAccessReviewsAsync(string? campaign, CancellationToken ct = default);
    Task<UserAccessReviewRecord?> FindAccessReviewAsync(long id, CancellationToken ct = default);
    Task AddAccessReviewAsync(UserAccessReviewRecord record, CancellationToken ct = default);

    /// <summary>Ids of org units that hold documents owned by uploadedBy (for scope checks).</summary>
    Task<long?> FindDocumentOrgUnitAsync(long documentId, CancellationToken ct = default);
    Task<IReadOnlyList<long>> ListDocumentsEligibleForDisposalAsync(DateTime utcNow, CancellationToken ct = default);
}

// ---------------------------------------------------------------------------
// Document lifecycle commands
// ---------------------------------------------------------------------------

public sealed record UploadEvidenceDocumentCommand(
    long KpiPerformanceRecordId, string FileName, string ContentType, string StoragePath, long SizeBytes,
    string? ChecksumSha256, EvidenceAccessLevel AccessLevel, string? DocumentCategory)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.EvidenceUpload; }

public sealed class UploadEvidenceDocumentValidator : AbstractValidator<UploadEvidenceDocumentCommand>
{
    public UploadEvidenceDocumentValidator()
    {
        RuleFor(x => x.KpiPerformanceRecordId).GreaterThan(0);
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(255);
        RuleFor(x => x.StoragePath).NotEmpty().MaximumLength(500);
        RuleFor(x => x.SizeBytes).GreaterThan(0);
        RuleFor(x => x.ContentType).NotEmpty().MaximumLength(120);
    }
}

public sealed record PromoteEvidenceVersionCommand(
    long DocumentId, string FileName, string ContentType, string StoragePath, long SizeBytes,
    string ChecksumSha256, string? ChangeNote)
    : ICommand<int>, IRequirePermission { public string RequiredPermission => BscPermissions.EvidenceManageVersions; }

public sealed class PromoteEvidenceVersionValidator : AbstractValidator<PromoteEvidenceVersionCommand>
{
    public PromoteEvidenceVersionValidator()
    {
        RuleFor(x => x.DocumentId).GreaterThan(0);
        RuleFor(x => x.FileName).NotEmpty().MaximumLength(255);
        RuleFor(x => x.StoragePath).NotEmpty().MaximumLength(500);
        RuleFor(x => x.ChecksumSha256).NotEmpty().MaximumLength(64);
    }
}

public sealed record CheckOutEvidenceCommand(long DocumentId) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.EvidenceManageVersions; }

public sealed record CheckInEvidenceCommand(long DocumentId) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.EvidenceManageVersions; }

public sealed record ApplyEvidenceLegalHoldCommand(long DocumentId, bool OnHold) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.EvidenceControl; }

public sealed record DisposeEvidenceCommand(long DocumentId) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.EvidenceControl; }

public sealed record SetEvidenceRetentionPolicyCommand(long DocumentId, long? RetentionPolicyId, DateTime? DisposeAfterUtc)
    : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.EvidenceControl; }

public sealed record SetEvidenceAccessLevelCommand(long DocumentId, EvidenceAccessLevel AccessLevel)
    : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.EvidenceControl; }

public sealed record DownloadEvidenceCommand(long DocumentId, string? ClientIp) : IQuery<(bool Allowed, string? Reason, EvidenceDocument? Document)>, IRequirePermission
{ public string RequiredPermission => BscPermissions.EvidenceDownload; }

public sealed record SearchEvidenceDocumentsQuery(ListQueryRequest Filter, long? KpiRecordId = null, EvidenceDocumentStatus? Status = null)
    : IQuery<PagedResult<EvidenceDocument>>, IRequirePermission { public string RequiredPermission => BscPermissions.EvidenceRead; }

public sealed record GetEvidenceVersionHistoryQuery(long DocumentId)
    : IQuery<IReadOnlyList<EvidenceDocumentVersion>>, IRequirePermission { public string RequiredPermission => BscPermissions.EvidenceRead; }

public sealed record GetEvidenceAccessLogQuery(long DocumentId)
    : IQuery<IReadOnlyList<EvidenceAccessLog>>, IRequirePermission { public string RequiredPermission => BscPermissions.EvidenceRead; }

// ---------------------------------------------------------------------------
// Retention / SoD / access review
// ---------------------------------------------------------------------------

public sealed record CreateRetentionPolicyCommand(string PolicyName, string? AppliesToCategory, int RetentionMonths,
    string DisposalAction, bool RequiresLegalApproval)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.EvidenceControl; }

public sealed class CreateRetentionPolicyValidator : AbstractValidator<CreateRetentionPolicyCommand>
{
    public CreateRetentionPolicyValidator()
    {
        RuleFor(x => x.PolicyName).NotEmpty().MaximumLength(120);
        RuleFor(x => x.RetentionMonths).InclusiveBetween(1, 600);
    }
}

public sealed record RunRetentionSweepCommand : ICommand<int>;

public sealed record CreateSoDRuleCommand(string PermissionKeyA, string PermissionKeyB, SoDConflictSeverity Severity, string? Description)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.EvidenceAccessReview; }

public sealed record CheckSoDComplianceQuery(IReadOnlyList<string> HeldPermissions)
    : IQuery<IReadOnlyList<SoDConflictResult>>, IRequirePermission { public string RequiredPermission => BscPermissions.EvidenceAccessReview; }

public sealed record SoDConflictResult(long RuleId, string PermissionKeyA, string PermissionKeyB, SoDConflictSeverity Severity, string? Description);

public sealed record CreateAccessReviewCommand(string Campaign, string SubjectUserId, string SubjectUserName, string ScopeSummary, string RolesCsv)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.EvidenceAccessReview; }

public sealed record RecordAccessReviewDecisionCommand(long ReviewId, AccessReviewDecision Decision, string? Justification)
    : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.EvidenceAccessReview; }

public sealed record ListAccessReviewsQuery(string? Campaign = null)
    : IQuery<IReadOnlyList<UserAccessReviewRecord>>, IRequirePermission { public string RequiredPermission => BscPermissions.EvidenceAccessReview; }

public sealed record ListRetentionPoliciesQuery()
    : IQuery<IReadOnlyList<DocumentRetentionPolicy>>, IRequirePermission { public string RequiredPermission => BscPermissions.EvidenceRead; }

// ---------------------------------------------------------------------------
// Handlers
// ---------------------------------------------------------------------------

public sealed class DocumentControlCommandHandlers(
    IDocumentControlRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    ILogger<DocumentControlCommandHandlers> logger)
    : IRequestHandler<UploadEvidenceDocumentCommand, Result<long>>,
      IRequestHandler<PromoteEvidenceVersionCommand, Result<int>>,
      IRequestHandler<CheckOutEvidenceCommand, Result>,
      IRequestHandler<CheckInEvidenceCommand, Result>,
      IRequestHandler<ApplyEvidenceLegalHoldCommand, Result>,
      IRequestHandler<DisposeEvidenceCommand, Result>,
      IRequestHandler<SetEvidenceRetentionPolicyCommand, Result>,
      IRequestHandler<SetEvidenceAccessLevelCommand, Result>,
      IRequestHandler<CreateRetentionPolicyCommand, Result<long>>,
      IRequestHandler<RunRetentionSweepCommand, Result<int>>,
      IRequestHandler<CreateSoDRuleCommand, Result<long>>,
      IRequestHandler<CreateAccessReviewCommand, Result<long>>,
      IRequestHandler<RecordAccessReviewDecisionCommand, Result>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result<long>> Handle(UploadEvidenceDocumentCommand request, CancellationToken ct)
    {
        var res = EvidenceDocument.AttachDocument(request.KpiPerformanceRecordId, request.FileName, request.ContentType,
            request.StoragePath, request.SizeBytes, Actor, request.AccessLevel, request.DocumentCategory,
            request.ChecksumSha256, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        var document = res.Value!;
        await repo.AddDocumentAsync(document, ct);
        await repo.AddVersionAsync(EvidenceDocumentVersion.Append(document.Id, 1, document.FileName, document.ContentType,
            document.StoragePath, document.FileSizeBytes, request.ChecksumSha256 ?? string.Empty, Actor,
            "Initial version", true, DateTime.UtcNow), ct);
        await repo.AddAccessLogAsync(EvidenceAccessLog.Record(document.Id, EvidenceAccessAction.Upload, Actor, true,
            null, null, DateTime.UtcNow), ct);
        await uow.SaveChangesAsync(ct);
        logger.LogInformation("Evidence document {DocumentId} uploaded by {Actor}", document.Id, Actor);
        return Result<long>.Success(document.Id);
    }

    public async Task<Result<int>> Handle(PromoteEvidenceVersionCommand request, CancellationToken ct)
    {
        var document = await repo.FindDocumentAsync(request.DocumentId, ct);
        if (document is null) return Result<int>.Failure("Evidence document not found.");
        if (document.LegalHold) return Result<int>.Failure("The document is under legal hold; new versions are blocked.");

        var current = await repo.FindCurrentVersionAsync(document.Id, ct);
        if (current is not null) current.MarkSuperseded(Actor);
        var nextVersion = document.VersionNumber + 1;
        var promote = document.PromoteVersion(request.ChecksumSha256, Actor);
        if (promote.IsFailure) return Result<int>.Failure(promote.Error!);
        document.SetStoragePathOnNewVersion(request.FileName, request.ContentType, request.StoragePath, request.SizeBytes);

        await repo.AddVersionAsync(EvidenceDocumentVersion.Append(document.Id, nextVersion, request.FileName,
            request.ContentType, request.StoragePath, request.SizeBytes, request.ChecksumSha256, Actor,
            request.ChangeNote, true, DateTime.UtcNow), ct);
        await repo.AddAccessLogAsync(EvidenceAccessLog.Record(document.Id, EvidenceAccessAction.NewVersion, Actor, true,
            $"v{nextVersion}", null, DateTime.UtcNow), ct);
        await uow.SaveChangesAsync(ct);
        return Result<int>.Success(nextVersion);
    }

    public async Task<Result> Handle(CheckOutEvidenceCommand request, CancellationToken ct)
    {
        var document = await repo.FindDocumentAsync(request.DocumentId, ct);
        if (document is null) return Result.Failure("Evidence document not found.");
        var res = document.CheckOut(Actor, DateTime.UtcNow);
        await LogAccessAsync(document.Id, EvidenceAccessAction.CheckOut, res, ct);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(CheckInEvidenceCommand request, CancellationToken ct)
    {
        var document = await repo.FindDocumentAsync(request.DocumentId, ct);
        if (document is null) return Result.Failure("Evidence document not found.");
        var res = document.CheckIn(Actor, Actor);
        await LogAccessAsync(document.Id, EvidenceAccessAction.CheckIn, res, ct);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(ApplyEvidenceLegalHoldCommand request, CancellationToken ct)
    {
        var document = await repo.FindDocumentAsync(request.DocumentId, ct);
        if (document is null) return Result.Failure("Evidence document not found.");
        var res = document.ApplyLegalHold(request.OnHold, Actor);
        await LogAccessAsync(document.Id, request.OnHold ? EvidenceAccessAction.LegalHoldApplied : EvidenceAccessAction.LegalHoldRemoved, res, ct);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        logger.LogWarning("Legal hold {State} on evidence {DocumentId} by {Actor}", request.OnHold ? "APPLIED" : "REMOVED", document.Id, Actor);
        return Result.Success();
    }

    public async Task<Result> Handle(DisposeEvidenceCommand request, CancellationToken ct)
    {
        var document = await repo.FindDocumentAsync(request.DocumentId, ct);
        if (document is null) return Result.Failure("Evidence document not found.");
        var res = document.MarkDisposed(Actor);
        await LogAccessAsync(document.Id, EvidenceAccessAction.Disposed, res, ct);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(SetEvidenceRetentionPolicyCommand request, CancellationToken ct)
    {
        var document = await repo.FindDocumentAsync(request.DocumentId, ct);
        if (document is null) return Result.Failure("Evidence document not found.");
        document.SetRetentionPolicy(request.RetentionPolicyId, request.DisposeAfterUtc, Actor);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(SetEvidenceAccessLevelCommand request, CancellationToken ct)
    {
        var document = await repo.FindDocumentAsync(request.DocumentId, ct);
        if (document is null) return Result.Failure("Evidence document not found.");
        document.SetAccessLevel(request.AccessLevel, Actor);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<long>> Handle(CreateRetentionPolicyCommand request, CancellationToken ct)
    {
        var res = DocumentRetentionPolicy.Create(request.PolicyName, request.AppliesToCategory,
            request.RetentionMonths, request.DisposalAction, request.RequiresLegalApproval, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddRetentionPolicyAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }

    /// <summary>Flags documents whose retention window elapsed (the Hangfire job acts on the result).</summary>
    public async Task<Result<int>> Handle(RunRetentionSweepCommand request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var eligible = await repo.ListDocumentsEligibleForDisposalAsync(now, ct);
        logger.LogInformation("Retention sweep: {Count} documents are eligible for disposal review", eligible.Count);
        return Result<int>.Success(eligible.Count);
    }

    public async Task<Result<long>> Handle(CreateSoDRuleCommand request, CancellationToken ct)
    {
        var res = SegregationOfDutiesRule.Create(request.PermissionKeyA, request.PermissionKeyB, request.Severity, request.Description, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddSoDRuleAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result<long>> Handle(CreateAccessReviewCommand request, CancellationToken ct)
    {
        var res = UserAccessReviewRecord.Create(request.Campaign, request.SubjectUserId, request.SubjectUserName,
            request.ScopeSummary, request.RolesCsv, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddAccessReviewAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result> Handle(RecordAccessReviewDecisionCommand request, CancellationToken ct)
    {
        var review = await repo.FindAccessReviewAsync(request.ReviewId, ct);
        if (review is null) return Result.Failure("Access review record not found.");
        var res = review.RecordDecision(request.Decision, Actor, request.Justification);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    private async Task LogAccessAsync(long documentId, EvidenceAccessAction action, Result outcome, CancellationToken ct)
    {
        await repo.AddAccessLogAsync(EvidenceAccessLog.Record(documentId, action, Actor,
            outcome.IsSuccess, outcome.IsFailure ? outcome.Error : null, null, DateTime.UtcNow), ct);
    }
}

public sealed class DocumentControlQueryHandlers(
    IDocumentControlRepository repo,
    IOrgScopeAccessService orgScope,
    ICurrentUserContext currentUser)
    : IRequestHandler<DownloadEvidenceCommand, (bool Allowed, string? Reason, EvidenceDocument? Document)>,
      IRequestHandler<SearchEvidenceDocumentsQuery, PagedResult<EvidenceDocument>>,
      IRequestHandler<GetEvidenceVersionHistoryQuery, IReadOnlyList<EvidenceDocumentVersion>>,
      IRequestHandler<GetEvidenceAccessLogQuery, IReadOnlyList<EvidenceAccessLog>>,
      IRequestHandler<CheckSoDComplianceQuery, IReadOnlyList<SoDConflictResult>>,
      IRequestHandler<ListAccessReviewsQuery, IReadOnlyList<UserAccessReviewRecord>>,
      IRequestHandler<ListRetentionPoliciesQuery, IReadOnlyList<DocumentRetentionPolicy>>
{
    public async Task<(bool Allowed, string? Reason, EvidenceDocument? Document)> Handle(DownloadEvidenceCommand request, CancellationToken ct)
    {
        var document = await repo.FindDocumentAsync(request.DocumentId, ct);
        if (document is null) return (false, "Document not found.", null);

        var allowedOrgUnits = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        var docOrgUnit = await repo.FindDocumentOrgUnitAsync(document.Id, ct);
        var inScope = docOrgUnit is null || allowedOrgUnits is null || allowedOrgUnits.Contains(docOrgUnit.Value);
        var allowed = document.CanBeAccessedBy(currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : string.Empty,
            _ => inScope, currentUser.HasUnrestrictedEnterpriseScope);

        await repo.AddAccessLogAsync(EvidenceAccessLog.Record(document.Id, EvidenceAccessAction.Download,
            currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "ANONYMOUS", allowed,
            allowed ? null : "Access denied by document scope policy", request.ClientIp, DateTime.UtcNow), ct);
        return (allowed, allowed ? null : "Access denied by document scope policy", document);
    }

    public async Task<PagedResult<EvidenceDocument>> Handle(SearchEvidenceDocumentsQuery request, CancellationToken ct)
    {
        var allowed = await orgScope.GetAccessibleOrgUnitIdsAsync(ct);
        return await repo.SearchDocumentsAsync(request.Filter, request.KpiRecordId, request.Status, allowed, ct);
    }

    public Task<IReadOnlyList<EvidenceDocumentVersion>> Handle(GetEvidenceVersionHistoryQuery request, CancellationToken ct) =>
        repo.ListVersionsAsync(request.DocumentId, ct);

    public Task<IReadOnlyList<EvidenceAccessLog>> Handle(GetEvidenceAccessLogQuery request, CancellationToken ct) =>
        repo.ListAccessLogsAsync(request.DocumentId, 200, ct);

    public async Task<IReadOnlyList<SoDConflictResult>> Handle(CheckSoDComplianceQuery request, CancellationToken ct)
    {
        var rules = await repo.ListSoDRulesAsync(ct: ct);
        return rules.Where(r => r.IsActive && r.ConflictsWith(request.HeldPermissions))
            .Select(r => new SoDConflictResult(r.Id, r.PermissionKeyA, r.PermissionKeyB, r.Severity, r.Description))
            .ToList();
    }

    public Task<IReadOnlyList<UserAccessReviewRecord>> Handle(ListAccessReviewsQuery request, CancellationToken ct) =>
        repo.ListAccessReviewsAsync(request.Campaign, ct);

    public Task<IReadOnlyList<DocumentRetentionPolicy>> Handle(ListRetentionPoliciesQuery request, CancellationToken ct) =>
        repo.ListRetentionPoliciesAsync(ct);
}
