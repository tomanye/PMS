using System.Text.RegularExpressions;
using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.Governance;

public enum NotificationChannel
{
    InApp = 1,
    Email = 2,
    Sms = 3
}

public enum NotificationDigestFrequency
{
    Immediate = 1,
    Daily = 2,
    Weekly = 3
}

/// <summary>Per-user, per-category notification channel preferences. Missing rows default to In-App enabled.</summary>
public sealed class NotificationPreference : Entity<long>
{
    private NotificationPreference() { }

    public string EmployeeId { get; private set; } = string.Empty;
    /// <summary>Notification category, e.g. Approvals, KpiTracking, PIP, Feedback360, ScheduledReport, Discussion.</summary>
    public string Category { get; private set; } = "General";
    public bool InAppEnabled { get; private set; } = true;
    public bool EmailEnabled { get; private set; }
    public bool SmsEnabled { get; private set; }
    public NotificationDigestFrequency DigestFrequency { get; private set; } = NotificationDigestFrequency.Immediate;

    public static Result<NotificationPreference> Create(
        string employeeId, string category, bool inApp, bool email, bool sms, NotificationDigestFrequency digest)
    {
        if (string.IsNullOrWhiteSpace(employeeId)) return Result<NotificationPreference>.Failure("Employee is required.");
        if (string.IsNullOrWhiteSpace(category)) return Result<NotificationPreference>.Failure("Category is required.");

        return Result<NotificationPreference>.Success(new NotificationPreference
        {
            EmployeeId = employeeId.Trim(),
            Category = category.Trim(),
            InAppEnabled = inApp,
            EmailEnabled = email,
            SmsEnabled = sms,
            DigestFrequency = digest,
            CreatedBy = employeeId
        });
    }

    public void Update(bool inApp, bool email, bool sms, NotificationDigestFrequency digest, string actorId)
    {
        InAppEnabled = inApp;
        EmailEnabled = email;
        SmsEnabled = sms;
        DigestFrequency = digest;
        TouchRevision(actorId);
    }

    public bool AllowsChannel(NotificationChannel channel) => channel switch
    {
        NotificationChannel.InApp => InAppEnabled,
        NotificationChannel.Email => EmailEnabled,
        NotificationChannel.Sms => SmsEnabled,
        _ => false
    };
}

/// <summary>Configurable bilingual (English / Amharic) message template rendered per channel.</summary>
public sealed class NotificationTemplate : Entity<long>
{
    private NotificationTemplate() { }

    public string TemplateKey { get; private set; } = string.Empty;
    public string Language { get; private set; } = "en"; // "en" | "am"
    public NotificationChannel Channel { get; private set; } = NotificationChannel.InApp;
    public string Subject { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    public bool IsActive { get; private set; } = true;

    public static Result<NotificationTemplate> Create(
        string templateKey, string language, NotificationChannel channel, string subject, string body, string actorId)
    {
        if (string.IsNullOrWhiteSpace(templateKey)) return Result<NotificationTemplate>.Failure("Template key is required.");
        if (language is not ("en" or "am")) return Result<NotificationTemplate>.Failure("Language must be 'en' or 'am'.");
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(body))
            return Result<NotificationTemplate>.Failure("Template subject and body are required.");

        return Result<NotificationTemplate>.Success(new NotificationTemplate
        {
            TemplateKey = templateKey.Trim(),
            Language = language,
            Channel = channel,
            Subject = subject.Trim(),
            Body = body.Trim(),
            CreatedBy = actorId
        });
    }

    public static string Render(string template, IReadOnlyDictionary<string, string> placeholders)
    {
        var rendered = template;
        foreach (var (key, value) in placeholders)
            rendered = rendered.Replace("{{" + key + "}}", value, StringComparison.Ordinal);
        return rendered;
    }

    public void Update(string subject, string body, bool isActive, string actorId)
    {
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(body))
            return;
        Subject = subject.Trim();
        Body = body.Trim();
        IsActive = isActive;
        TouchRevision(actorId);
    }
}

public sealed record DiscussionCommentCreatedDomainEvent(
    long ThreadId, long CommentId, string AuthorEmployeeId, string SubjectType, long SubjectEntityId,
    IReadOnlyList<string> MentionedEmployeeIds) : DomainEventBase;

/// <summary>A discussion thread attached to any business subject (objective, KPI, initiative, evaluation, scorecard...).</summary>
public sealed class DiscussionThread : AggregateRoot<long>
{
    private readonly List<DiscussionComment> _comments = [];
    private DiscussionThread() { }

    public string SubjectType { get; private set; } = string.Empty;
    public long SubjectEntityId { get; private set; }
    public long? OrgUnitId { get; private set; }
    public string? Title { get; private set; }
    public string CreatedByEmployeeId { get; private set; } = string.Empty;
    public bool IsLocked { get; private set; }

    public IReadOnlyCollection<DiscussionComment> Comments => _comments.OrderBy(c => c.CreatedAtUtc).ToList().AsReadOnly();

    public static Result<DiscussionThread> Start(
        string subjectType, long subjectEntityId, long? orgUnitId, string? title, string createdByEmployeeId)
    {
        if (string.IsNullOrWhiteSpace(subjectType)) return Result<DiscussionThread>.Failure("A subject type is required.");
        if (subjectEntityId <= 0) return Result<DiscussionThread>.Failure("A subject entity is required.");
        if (string.IsNullOrWhiteSpace(createdByEmployeeId)) return Result<DiscussionThread>.Failure("Author identity is required.");

        return Result<DiscussionThread>.Success(new DiscussionThread
        {
            SubjectType = subjectType.Trim(),
            SubjectEntityId = subjectEntityId,
            OrgUnitId = orgUnitId,
            Title = string.IsNullOrWhiteSpace(title) ? null : title.Trim(),
            CreatedByEmployeeId = createdByEmployeeId.Trim(),
            CreatedBy = createdByEmployeeId
        });
    }

    public Result AddComment(string authorEmployeeId, string body, DateTime utcNow)
    {
        if (IsLocked) return Result.Failure("This discussion is locked.");
        if (string.IsNullOrWhiteSpace(body)) return Result.Failure("Comment body is required.");
        if (body.Length > 4000) return Result.Failure("Comment body must be at most 4000 characters.");

        var comment = DiscussionComment.Compose(Id, authorEmployeeId, body, utcNow);
        _comments.Add(comment);
        TouchRevision(authorEmployeeId);
        RaiseDomainEvent(new DiscussionCommentCreatedDomainEvent(
            Id, comment.Id, authorEmployeeId, SubjectType, SubjectEntityId, DiscussionComment.ExtractMentions(body)));
        return Result.Success();
    }

    public void AttachComment(DiscussionComment comment)
    {
        if (comment.DiscussionThreadId == Id) _comments.Add(comment);
    }

    public void Lock(string actorId) { IsLocked = true; TouchRevision(actorId); }
    public void Unlock(string actorId) { IsLocked = false; TouchRevision(actorId); }
}

public sealed class DiscussionComment : Entity<long>
{
    private DiscussionComment() { }

    public long DiscussionThreadId { get; private set; }
    public string AuthorEmployeeId { get; private set; } = string.Empty;
    public string Body { get; private set; } = string.Empty;
    /// <summary>Comma-separated employee ids extracted from @mentions in the body.</summary>
    public string? MentionsCsv { get; private set; }
    public DateTime? EditedAtUtc { get; private set; }
    public DateTime CreatedAtUtc { get; private set; }

    internal static DiscussionComment Compose(long threadId, string authorEmployeeId, string body, DateTime utcNow) =>
        new()
        {
            DiscussionThreadId = threadId,
            AuthorEmployeeId = authorEmployeeId.Trim(),
            Body = body.Trim(),
            MentionsCsv = ExtractMentionsCsv(body),
            CreatedAtUtc = utcNow,
            CreatedBy = authorEmployeeId
        };

    /// <summary>Mentions use the form @00001234 (employee id) or @name.surname (resolved by the caller).</summary>
    public static IReadOnlyList<string> ExtractMentions(string body)
    {
        if (string.IsNullOrWhiteSpace(body)) return [];
        var matches = Regex.Matches(body, @"(?<![\w])@([A-Za-z0-9_.\-]{2,40})");
        var seen = new List<string>();
        foreach (Match m in matches)
        {
            var token = m.Groups[1].Value;
            if (token.Length >= 2 && !seen.Contains(token, StringComparer.OrdinalIgnoreCase))
                seen.Add(token);
        }
        return seen;
    }

    private static string? ExtractMentionsCsv(string body)
    {
        var mentions = ExtractMentions(body);
        return mentions.Count == 0 ? null : string.Join(',', mentions);
    }

    public Result Edit(string actorEmployeeId, string newBody)
    {
        if (!AuthorEmployeeId.Equals(actorEmployeeId, StringComparison.OrdinalIgnoreCase))
            return Result.Failure("Only the comment author may edit a comment.");
        if (string.IsNullOrWhiteSpace(newBody)) return Result.Failure("Comment body is required.");
        Body = newBody.Trim();
        MentionsCsv = ExtractMentionsCsv(newBody);
        EditedAtUtc = DateTime.UtcNow;
        TouchRevision(actorEmployeeId);
        return Result.Success();
    }
}
