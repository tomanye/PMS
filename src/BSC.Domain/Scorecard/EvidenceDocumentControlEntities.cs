using System.Security.Cryptography;
using System.Text;
using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.Scorecard;

public enum EvidenceDocumentStatus
{
    Draft = 1,
    CheckedIn = 2,
    CheckedOut = 3,
    Superseded = 4,
    Disposed = 5,
    OnHold = 6
}

public enum EvidenceAccessLevel
{
    OwnerOnly = 1,
    OrgUnit = 2,
    Enterprise = 3
}

public enum EvidenceAccessAction
{
    View = 1,
    Download = 2,
    Upload = 3,
    NewVersion = 4,
    CheckOut = 5,
    CheckIn = 6,
    LegalHoldApplied = 7,
    LegalHoldRemoved = 8,
    Disposed = 9,
    AccessDenied = 10
}

/// <summary>
/// Extends the existing per-KPI evidence record with enterprise document-control
/// attributes: immutable version history, check-in/check-out, retention and
/// legal hold. Existing columns keep their meaning; new columns are nullable /
/// defaulted so the change is backward compatible.
/// </summary>
public sealed partial class EvidenceDocument : Entity<long>
{
    public int VersionNumber { get; private set; } = 1;
    public EvidenceDocumentStatus DocumentStatus { get; private set; } = EvidenceDocumentStatus.CheckedIn;
    public EvidenceAccessLevel AccessLevel { get; private set; } = EvidenceAccessLevel.OrgUnit;
    public string? ChecksumSha256 { get; private set; }
    public bool LegalHold { get; private set; }
    public long? RetentionPolicyId { get; private set; }
    public string? CheckedOutByEmployeeId { get; private set; }
    public DateTime? CheckedOutAtUtc { get; private set; }
    public string? DocumentCategory { get; private set; }
    public DateTime? DisposeAfterUtc { get; private set; }

    public static Result<EvidenceDocument> AttachDocument(
        long recordId, string fileName, string contentType, string storagePath, long sizeBytes, string uploadedBy,
        EvidenceAccessLevel accessLevel, string? documentCategory, string? checksumSha256, string actorId)
    {
        if (string.IsNullOrWhiteSpace(fileName) || string.IsNullOrWhiteSpace(storagePath))
            return Result<EvidenceDocument>.Failure("Evidence filename and storage path are required.");
        if (sizeBytes <= 0)
            return Result<EvidenceDocument>.Failure("Evidence file size must be greater than zero.");

        return Result<EvidenceDocument>.Success(new EvidenceDocument
        {
            KpiPerformanceRecordId = recordId,
            FileName = fileName.Trim(),
            ContentType = contentType.Trim(),
            StoragePath = storagePath.Trim(),
            FileSizeBytes = sizeBytes,
            UploadedBy = uploadedBy.Trim(),
            VersionNumber = 1,
            DocumentStatus = EvidenceDocumentStatus.CheckedIn,
            AccessLevel = accessLevel,
            ChecksumSha256 = checksumSha256,
            DocumentCategory = string.IsNullOrWhiteSpace(documentCategory) ? null : documentCategory.Trim(),
            CreatedBy = actorId
        });
    }

    public bool CanBeAccessedBy(string employeeId, Func<string, bool> isInOwningOrgUnit, bool isEnterpriseReader)
    {
        if (DocumentStatus == EvidenceDocumentStatus.Disposed && !LegalHold) return false;
        if (isEnterpriseReader || AccessLevel == EvidenceAccessLevel.Enterprise) return true;
        if (string.IsNullOrWhiteSpace(employeeId)) return false;
        if (UploadedBy.Equals(employeeId, StringComparison.OrdinalIgnoreCase)) return true;
        if (AccessLevel == EvidenceAccessLevel.OwnerOnly) return false;
        return isInOwningOrgUnit(employeeId);
    }

    public Result CheckOut(string employeeId, DateTime utcNow)
    {
        if (LegalHold) return Result.Failure("The document is under legal hold; check-out is blocked.");
        if (DocumentStatus == EvidenceDocumentStatus.Disposed) return Result.Failure("Disposed documents cannot be checked out.");
        if (DocumentStatus == EvidenceDocumentStatus.CheckedOut)
            return Result.Failure($"The document is already checked out by {CheckedOutByEmployeeId}.");

        DocumentStatus = EvidenceDocumentStatus.CheckedOut;
        CheckedOutByEmployeeId = employeeId;
        CheckedOutAtUtc = utcNow;
        TouchRevision(employeeId);
        return Result.Success();
    }

    public Result CheckIn(string employeeId, string actorId)
    {
        if (DocumentStatus != EvidenceDocumentStatus.CheckedOut)
            return Result.Failure("The document is not checked out.");
        if (!string.Equals(CheckedOutByEmployeeId, employeeId, StringComparison.OrdinalIgnoreCase))
            return Result.Failure("Only the employee who checked the document out may check it in.");

        DocumentStatus = EvidenceDocumentStatus.CheckedIn;
        CheckedOutByEmployeeId = null;
        CheckedOutAtUtc = null;
        TouchRevision(actorId);
        return Result.Success();
    }

    public Result PromoteVersion(string newChecksum, string actorId)
    {
        if (DocumentStatus == EvidenceDocumentStatus.Disposed) return Result.Failure("Disposed documents cannot receive new versions.");
        VersionNumber++;
        ChecksumSha256 = newChecksum;
        if (DocumentStatus == EvidenceDocumentStatus.CheckedOut)
        {
            DocumentStatus = EvidenceDocumentStatus.CheckedIn;
            CheckedOutByEmployeeId = null;
            CheckedOutAtUtc = null;
        }
        TouchRevision(actorId);
        return Result.Success();
    }

    public Result ApplyLegalHold(bool onHold, string actorId)
    {
        if (onHold && DocumentStatus == EvidenceDocumentStatus.Disposed)
            return Result.Failure("Disposed documents cannot be placed under legal hold.");
        LegalHold = onHold;
        if (onHold) DocumentStatus = EvidenceDocumentStatus.OnHold;
        else if (DocumentStatus == EvidenceDocumentStatus.OnHold) DocumentStatus = EvidenceDocumentStatus.CheckedIn;
        TouchRevision(actorId);
        return Result.Success();
    }

    public Result MarkDisposed(string actorId)
    {
        if (LegalHold) return Result.Failure("Legal hold blocks disposal; remove the hold first.");
        if (DocumentStatus == EvidenceDocumentStatus.CheckedOut) return Result.Failure("Check the document in before disposal.");
        DocumentStatus = EvidenceDocumentStatus.Disposed;
        TouchRevision(actorId);
        return Result.Success();
    }

    public void SetRetentionPolicy(long? retentionPolicyId, DateTime? disposeAfterUtc, string actorId)
    {
        RetentionPolicyId = retentionPolicyId;
        DisposeAfterUtc = disposeAfterUtc;
        TouchRevision(actorId);
    }

    public void SetAccessLevel(EvidenceAccessLevel accessLevel, string actorId)
    {
        AccessLevel = accessLevel;
        TouchRevision(actorId);
    }

    /// <summary>Applies a newly uploaded file's physical attributes when promoting a version.</summary>
    public void SetStoragePathOnNewVersion(string fileName, string contentType, string storagePath, long sizeBytes)
    {
        FileName = fileName.Trim();
        ContentType = contentType.Trim();
        StoragePath = storagePath.Trim();
        FileSizeBytes = sizeBytes;
    }
}

/// <summary>Append-only version history for a controlled evidence document.</summary>
public sealed class EvidenceDocumentVersion : Entity<long>
{
    private EvidenceDocumentVersion() { }

    public long EvidenceDocumentId { get; private set; }
    public int VersionNumber { get; private set; }
    public string FileName { get; private set; } = string.Empty;
    public string ContentType { get; private set; } = string.Empty;
    public string StoragePath { get; private set; } = string.Empty;
    public long FileSizeBytes { get; private set; }
    public string ChecksumSha256 { get; private set; } = string.Empty;
    public string UploadedBy { get; private set; } = string.Empty;
    public string? ChangeNote { get; private set; }
    public bool IsCurrent { get; private set; }
    public DateTime UploadedAtUtc { get; private set; }

    public static EvidenceDocumentVersion Append(
        long evidenceDocumentId, int versionNumber, string fileName, string contentType, string storagePath,
        long sizeBytes, string checksumSha256, string uploadedBy, string? changeNote, bool isCurrent, DateTime utcNow) =>
        new()
        {
            EvidenceDocumentId = evidenceDocumentId,
            VersionNumber = versionNumber,
            FileName = fileName.Trim(),
            ContentType = contentType.Trim(),
            StoragePath = storagePath.Trim(),
            FileSizeBytes = sizeBytes,
            ChecksumSha256 = checksumSha256,
            UploadedBy = uploadedBy,
            ChangeNote = string.IsNullOrWhiteSpace(changeNote) ? null : changeNote.Trim(),
            IsCurrent = isCurrent,
            UploadedAtUtc = utcNow,
            CreatedBy = uploadedBy
        };

    public void MarkSuperseded(string actorId)
    {
        IsCurrent = false;
        TouchRevision(actorId);
    }
}

public sealed class DocumentRetentionPolicy : AggregateRoot<long>
{
    private DocumentRetentionPolicy() { }

    public string PolicyName { get; private set; } = string.Empty;
    public string? AppliesToCategory { get; private set; }
    public int RetentionMonths { get; private set; }
    public string DisposalAction { get; private set; } = "Archive";
    public bool RequiresLegalApprovalToDispose { get; private set; }
    public bool IsActive { get; private set; } = true;

    public static Result<DocumentRetentionPolicy> Create(
        string policyName, string? appliesToCategory, int retentionMonths, string disposalAction,
        bool requiresLegalApproval, string actorId)
    {
        if (string.IsNullOrWhiteSpace(policyName)) return Result<DocumentRetentionPolicy>.Failure("Policy name is required.");
        if (retentionMonths is < 1 or > 600) return Result<DocumentRetentionPolicy>.Failure("Retention must be between 1 and 600 months.");
        var action = string.IsNullOrWhiteSpace(disposalAction) ? "Archive" : disposalAction.Trim();
        if (action is not ("Archive" or "Delete" or "Review"))
            return Result<DocumentRetentionPolicy>.Failure("Disposal action must be Archive, Delete, or Review.");

        return Result<DocumentRetentionPolicy>.Success(new DocumentRetentionPolicy
        {
            PolicyName = policyName.Trim(),
            AppliesToCategory = string.IsNullOrWhiteSpace(appliesToCategory) ? null : appliesToCategory.Trim(),
            RetentionMonths = retentionMonths,
            DisposalAction = action,
            RequiresLegalApprovalToDispose = requiresLegalApproval,
            CreatedBy = actorId
        });
    }

    public DateTime? ComputeDisposeAfterUtc(DateTime fromUtc) => fromUtc.AddMonths(RetentionMonths);

    public void Deactivate(string actorId) { IsActive = false; TouchRevision(actorId); }
    public void Reactivate(string actorId) { IsActive = true; TouchRevision(actorId); }
}

/// <summary>Immutable audit trail of every controlled operation on an evidence document.</summary>
public sealed class EvidenceAccessLog : Entity<long>
{
    private EvidenceAccessLog() { }

    public long EvidenceDocumentId { get; private set; }
    public EvidenceAccessAction Action { get; private set; }
    public string ActorId { get; private set; } = string.Empty;
    public bool WasAllowed { get; private set; }
    public string? Reason { get; private set; }
    public string? ClientIp { get; private set; }
    public DateTime OccurredAtUtc { get; private set; }

    public static EvidenceAccessLog Record(
        long evidenceDocumentId, EvidenceAccessAction action, string actorId, bool wasAllowed,
        string? reason, string? clientIp, DateTime utcNow) =>
        new()
        {
            EvidenceDocumentId = evidenceDocumentId,
            Action = action,
            ActorId = string.IsNullOrWhiteSpace(actorId) ? "ANONYMOUS" : actorId,
            WasAllowed = wasAllowed,
            Reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim(),
            ClientIp = clientIp,
            OccurredAtUtc = utcNow,
            CreatedBy = actorId
        };
}

public enum SoDConflictSeverity
{
    Advisory = 1,
    Blocking = 2
}

/// <summary>Segregation-of-duties rule: two permission keys that must not co-exist for one actor.</summary>
public sealed class SegregationOfDutiesRule : Entity<long>
{
    private SegregationOfDutiesRule() { }

    public string PermissionKeyA { get; private set; } = string.Empty;
    public string PermissionKeyB { get; private set; } = string.Empty;
    public SoDConflictSeverity Severity { get; private set; } = SoDConflictSeverity.Advisory;
    public string? Description { get; private set; }
    public bool IsActive { get; private set; } = true;

    public static Result<SegregationOfDutiesRule> Create(
        string permissionKeyA, string permissionKeyB, SoDConflictSeverity severity, string? description, string actorId)
    {
        if (string.IsNullOrWhiteSpace(permissionKeyA) || string.IsNullOrWhiteSpace(permissionKeyB))
            return Result<SegregationOfDutiesRule>.Failure("Both conflicting permission keys are required.");
        if (permissionKeyA.Trim().Equals(permissionKeyB.Trim(), StringComparison.OrdinalIgnoreCase))
            return Result<SegregationOfDutiesRule>.Failure("A SoD rule must reference two different permissions.");

        return Result<SegregationOfDutiesRule>.Success(new SegregationOfDutiesRule
        {
            PermissionKeyA = permissionKeyA.Trim(),
            PermissionKeyB = permissionKeyB.Trim(),
            Severity = severity,
            Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim(),
            CreatedBy = actorId
        });
    }

    public bool Involves(string permissionKey) =>
        PermissionKeyA.Equals(permissionKey, StringComparison.OrdinalIgnoreCase) ||
        PermissionKeyB.Equals(permissionKey, StringComparison.OrdinalIgnoreCase);

    public bool ConflictsWith(IEnumerable<string> heldPermissions)
    {
        var held = heldPermissions.ToHashSet(StringComparer.OrdinalIgnoreCase);
        return held.Contains(PermissionKeyA) && held.Contains(PermissionKeyB);
    }

    public void SetActive(bool isActive, string actorId) { IsActive = isActive; TouchRevision(actorId); }
}

public enum AccessReviewDecision
{
    Pending = 1,
    Confirmed = 2,
    Modified = 3,
    Revoked = 4
}

/// <summary>One row of a periodic user access review (certification).</summary>
public sealed class UserAccessReviewRecord : AggregateRoot<long>
{
    private UserAccessReviewRecord() { }

    public string ReviewCampaign { get; private set; } = string.Empty;
    public string SubjectUserId { get; private set; } = string.Empty;
    public string SubjectUserName { get; private set; } = string.Empty;
    public string ScopeSummary { get; private set; } = "All permissions";
    public string RolesCsv { get; private set; } = string.Empty;
    public AccessReviewDecision Decision { get; private set; } = AccessReviewDecision.Pending;
    public string? ReviewerUserId { get; private set; }
    public DateTime? ReviewedAtUtc { get; private set; }
    public string? Justification { get; private set; }

    public static Result<UserAccessReviewRecord> Create(
        string campaign, string subjectUserId, string subjectUserName, string scopeSummary,
        string rolesCsv, string actorId)
    {
        if (string.IsNullOrWhiteSpace(campaign)) return Result<UserAccessReviewRecord>.Failure("A review campaign name is required.");
        if (string.IsNullOrWhiteSpace(subjectUserId)) return Result<UserAccessReviewRecord>.Failure("The reviewed user is required.");

        return Result<UserAccessReviewRecord>.Success(new UserAccessReviewRecord
        {
            ReviewCampaign = campaign.Trim(),
            SubjectUserId = subjectUserId.Trim(),
            SubjectUserName = subjectUserName.Trim(),
            ScopeSummary = string.IsNullOrWhiteSpace(scopeSummary) ? "All permissions" : scopeSummary.Trim(),
            RolesCsv = rolesCsv.Trim(),
            CreatedBy = actorId
        });
    }

    public Result RecordDecision(AccessReviewDecision decision, string reviewerUserId, string? justification)
    {
        if (decision == AccessReviewDecision.Pending) return Result.Failure("Record a concrete review decision.");
        if (decision != AccessReviewDecision.Confirmed && string.IsNullOrWhiteSpace(justification))
            return Result.Failure("A justification is required when access is modified or revoked.");

        Decision = decision;
        ReviewerUserId = reviewerUserId;
        ReviewedAtUtc = DateTime.UtcNow;
        Justification = string.IsNullOrWhiteSpace(justification) ? null : justification.Trim();
        TouchRevision(reviewerUserId);
        return Result.Success();
    }
}
