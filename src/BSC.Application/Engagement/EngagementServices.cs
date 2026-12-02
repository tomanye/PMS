using BSC.Application.Abstractions;
using BSC.Application.Communications;
using BSC.Domain.Governance;
using BSC.Shared;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BSC.Application.Engagement;

// ---------------------------------------------------------------------------
// Repository contract
// ---------------------------------------------------------------------------

public interface IEngagementRepository
{
    Task<NotificationPreference?> FindPreferenceAsync(string employeeId, string category, CancellationToken ct = default);
    Task<IReadOnlyList<NotificationPreference>> ListPreferencesAsync(string employeeId, CancellationToken ct = default);
    Task AddPreferenceAsync(NotificationPreference preference, CancellationToken ct = default);

    Task<IReadOnlyList<NotificationTemplate>> ListTemplatesAsync(string? templateKey = null, CancellationToken ct = default);
    Task<NotificationTemplate?> FindTemplateAsync(long id, CancellationToken ct = default);
    Task<NotificationTemplate?> FindTemplateAsync(string templateKey, string language, NotificationChannel channel, CancellationToken ct = default);
    Task AddTemplateAsync(NotificationTemplate template, CancellationToken ct = default);

    Task<DiscussionThread?> FindThreadAsync(long id, CancellationToken ct = default);
    Task<DiscussionThread?> FindThreadForSubjectAsync(string subjectType, long subjectEntityId, CancellationToken ct = default);
    Task<PagedResult<DiscussionThread>> SearchThreadsAsync(ListQueryRequest query, string? subjectType, long? subjectEntityId, CancellationToken ct = default);
    Task AddThreadAsync(DiscussionThread thread, CancellationToken ct = default);
    Task<DiscussionComment?> FindCommentAsync(long commentId, CancellationToken ct = default);

    /// <summary>Resolve @mention tokens (employee ids or emails) to employee ids.</summary>
    Task<IReadOnlyList<string>> ResolveMentionTokensAsync(IReadOnlyList<string> tokens, CancellationToken ct = default);
    Task<string?> FindEmployeeEmailAsync(string employeeId, CancellationToken ct = default);
}

/// <summary>Abstraction over outbound channel delivery (SMTP / SendGrid / Graph / SMS gateway).</summary>
public interface IChannelDispatcher
{
    /// <summary>Deliver an outbound email; returns false with a reason when the channel is not configured.</summary>
    Task<(bool Sent, string? Error)> SendEmailAsync(string toEmail, string subject, string body, CancellationToken ct = default);
    Task<(bool Sent, string? Error)> SendSmsAsync(string phoneNumber, string message, CancellationToken ct = default);
}

// ---------------------------------------------------------------------------
// Notification preferences
// ---------------------------------------------------------------------------

public sealed record SaveNotificationPreferenceCommand(string Category, bool InAppEnabled, bool EmailEnabled, bool SmsEnabled, NotificationDigestFrequency DigestFrequency)
    : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.NotificationPrefsUpdate; }

public sealed class SaveNotificationPreferenceValidator : AbstractValidator<SaveNotificationPreferenceCommand>
{
    public SaveNotificationPreferenceValidator() => RuleFor(x => x.Category).NotEmpty().MaximumLength(64);
}

public sealed record ListMyNotificationPreferencesQuery : IQuery<IReadOnlyList<NotificationPreference>>, IRequirePermission
{ public string RequiredPermission => BscPermissions.NotificationPrefsRead; }

public sealed record SaveNotificationTemplateCommand(string TemplateKey, string Language, NotificationChannel Channel, string Subject, string Body, bool IsActive)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.NotificationTemplatesManage; }

public sealed class SaveNotificationTemplateValidator : AbstractValidator<SaveNotificationTemplateCommand>
{
    public SaveNotificationTemplateValidator()
    {
        RuleFor(x => x.TemplateKey).NotEmpty().MaximumLength(80);
        RuleFor(x => x.Language).Must(l => l is "en" or "am").WithMessage("Language must be 'en' or 'am'.");
        RuleFor(x => x.Subject).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Body).NotEmpty().MaximumLength(4000);
    }
}

public sealed record ListNotificationTemplatesQuery : IQuery<IReadOnlyList<NotificationTemplate>>, IRequirePermission
{ public string RequiredPermission => BscPermissions.NotificationPrefsRead; }

public sealed record DispatchNotificationCommand(
    string RecipientEmployeeId, string Category, string TemplateKey, IReadOnlyDictionary<string, string> Placeholders,
    string? FallbackTitle, string? FallbackMessage, NotificationChannel[] Channels)
    : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.NotificationPrefsUpdate; }

// ---------------------------------------------------------------------------
// Discussion threads
// ---------------------------------------------------------------------------

public sealed record StartDiscussionThreadCommand(string SubjectType, long SubjectEntityId, long? OrgUnitId, string? Title)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.DiscussionsParticipate; }

public sealed record AddDiscussionCommentCommand(long ThreadId, string Body) : ICommand<long>, IRequirePermission
{ public string RequiredPermission => BscPermissions.DiscussionsParticipate; }

public sealed class AddDiscussionCommentValidator : AbstractValidator<AddDiscussionCommentCommand>
{
    public AddDiscussionCommentValidator() => RuleFor(x => x.Body).NotEmpty().MaximumLength(4000);
}

public sealed record EditDiscussionCommentCommand(long CommentId, string Body) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.DiscussionsParticipate; }

public sealed record LockDiscussionThreadCommand(long ThreadId, bool Lock) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.DiscussionsParticipate; }

public sealed record GetDiscussionThreadQuery(long ThreadId) : IQuery<DiscussionThread?>, IRequirePermission
{ public string RequiredPermission => BscPermissions.DiscussionsRead; }

public sealed record FindDiscussionForSubjectQuery(string SubjectType, long SubjectEntityId) : IQuery<DiscussionThread?>, IRequirePermission
{ public string RequiredPermission => BscPermissions.DiscussionsRead; }

public sealed record SearchDiscussionsQuery(ListQueryRequest Filter, string? SubjectType = null, long? SubjectEntityId = null)
    : IQuery<PagedResult<DiscussionThread>>, IRequirePermission { public string RequiredPermission => BscPermissions.DiscussionsRead; }

// ---------------------------------------------------------------------------
// Handlers
// ---------------------------------------------------------------------------

public sealed class EngagementPreferenceHandlers(
    IEngagementRepository repo, IUnitOfWork uow, ICurrentUserContext currentUser)
    : IRequestHandler<SaveNotificationPreferenceCommand, Result>,
      IRequestHandler<ListMyNotificationPreferencesQuery, IReadOnlyList<NotificationPreference>>,
      IRequestHandler<SaveNotificationTemplateCommand, Result<long>>,
      IRequestHandler<ListNotificationTemplatesQuery, IReadOnlyList<NotificationTemplate>>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result> Handle(SaveNotificationPreferenceCommand request, CancellationToken ct)
    {
        var existing = await repo.FindPreferenceAsync(Actor, request.Category, ct);
        if (existing is null)
        {
            var res = NotificationPreference.Create(Actor, request.Category, request.InAppEnabled,
                request.EmailEnabled, request.SmsEnabled, request.DigestFrequency);
            if (res.IsFailure) return Result.Failure(res.Error!);
            await repo.AddPreferenceAsync(res.Value!, ct);
        }
        else
        {
            existing.Update(request.InAppEnabled, request.EmailEnabled, request.SmsEnabled, request.DigestFrequency, Actor);
        }
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public Task<IReadOnlyList<NotificationPreference>> Handle(ListMyNotificationPreferencesQuery request, CancellationToken ct) =>
        repo.ListPreferencesAsync(Actor, ct);

    public async Task<Result<long>> Handle(SaveNotificationTemplateCommand request, CancellationToken ct)
    {
        var res = NotificationTemplate.Create(request.TemplateKey, request.Language, request.Channel, request.Subject, request.Body, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        var template = res.Value!;
        template.Update(request.Subject, request.Body, request.IsActive, Actor);
        await repo.AddTemplateAsync(template, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(template.Id);
    }

    public Task<IReadOnlyList<NotificationTemplate>> Handle(ListNotificationTemplatesQuery request, CancellationToken ct) =>
        repo.ListTemplatesAsync(ct: ct);
}

public sealed class NotificationDispatchHandler(
    IEngagementRepository engagementRepo,
    ICommunicationsRepository comms,
    IRealtimeNotificationPublisher realtime,
    IChannelDispatcher dispatcher,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    ILogger<NotificationDispatchHandler> logger)
    : IRequestHandler<DispatchNotificationCommand, Result>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result> Handle(DispatchNotificationCommand request, CancellationToken ct)
    {
        var preference = await engagementRepo.FindPreferenceAsync(request.RecipientEmployeeId, request.Category, ct);
        bool inAppAllowed = preference?.InAppEnabled ?? true;
        bool emailAllowed = preference?.EmailEnabled ?? false;
        bool smsAllowed = preference?.SmsEnabled ?? false;

        var subject = request.FallbackTitle ?? "Notification";
        var body = request.FallbackMessage ?? string.Empty;
        var template = await engagementRepo.FindTemplateAsync(request.TemplateKey, "en", NotificationChannel.Email, ct);
        if (template is not null)
        {
            subject = NotificationTemplate.Render(template.Subject, request.Placeholders);
            body = NotificationTemplate.Render(template.Body, request.Placeholders);
        }

        if (inAppAllowed)
        {
            var message = new NotificationMessage
            {
                RecipientEmployeeId = request.RecipientEmployeeId,
                Title = subject,
                Message = body,
                Category = request.Category,
                CreatedAtUtc = DateTime.UtcNow
            };
            await comms.AddNotificationAsync(message, ct);
            await realtime.PublishEmployeeNotificationAsync(request.RecipientEmployeeId, message, ct);
        }

        if (emailAllowed && request.Channels.Contains(NotificationChannel.Email))
        {
            var email = await engagementRepo.FindEmployeeEmailAsync(request.RecipientEmployeeId, ct);
            if (!string.IsNullOrWhiteSpace(email))
            {
                var (sent, error) = await dispatcher.SendEmailAsync(email, subject, body, ct);
                if (!sent) logger.LogWarning("Email delivery to {Employee} failed: {Error}", request.RecipientEmployeeId, error);
            }
        }

        if (smsAllowed && request.Channels.Contains(NotificationChannel.Sms))
        {
            var (sent, error) = await dispatcher.SendSmsAsync(request.RecipientEmployeeId, body, ct);
            if (!sent) logger.LogWarning("SMS delivery to {Employee} failed: {Error}", request.RecipientEmployeeId, error);
        }

        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}

public sealed class DiscussionHandlers(
    IEngagementRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser,
    IRealtimeNotificationPublisher realtime,
    ICommunicationsRepository comms,
    ILogger<DiscussionHandlers> logger)
    : IRequestHandler<StartDiscussionThreadCommand, Result<long>>,
      IRequestHandler<AddDiscussionCommentCommand, Result<long>>,
      IRequestHandler<EditDiscussionCommentCommand, Result>,
      IRequestHandler<LockDiscussionThreadCommand, Result>,
      IRequestHandler<GetDiscussionThreadQuery, DiscussionThread?>,
      IRequestHandler<FindDiscussionForSubjectQuery, DiscussionThread?>,
      IRequestHandler<SearchDiscussionsQuery, PagedResult<DiscussionThread>>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result<long>> Handle(StartDiscussionThreadCommand request, CancellationToken ct)
    {
        var existing = await repo.FindThreadForSubjectAsync(request.SubjectType, request.SubjectEntityId, ct);
        if (existing is not null) return Result<long>.Success(existing.Id);

        var res = DiscussionThread.Start(request.SubjectType, request.SubjectEntityId, request.OrgUnitId, request.Title, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddThreadAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result<long>> Handle(AddDiscussionCommentCommand request, CancellationToken ct)
    {
        var thread = await repo.FindThreadAsync(request.ThreadId, ct);
        if (thread is null) return Result<long>.Failure("Discussion thread not found.");
        var res = thread.AddComment(Actor, request.Body, DateTime.UtcNow);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await uow.SaveChangesAsync(ct);

        // @mentions become notifications and activity feed items.
        var comments = thread.Comments.ToList();
        var last = comments.LastOrDefault();
        if (last is not null)
        {
            var tokens = DiscussionComment.ExtractMentions(request.Body);
            var mentionedIds = await repo.ResolveMentionTokensAsync(tokens, ct);
            foreach (var mentioned in mentionedIds.Where(m => !m.Equals(Actor, StringComparison.OrdinalIgnoreCase)))
            {
                var message = new NotificationMessage
                {
                    RecipientEmployeeId = mentioned,
                    Title = "You were mentioned",
                    Message = $"{Actor} mentioned you in a discussion on {thread.SubjectType} #{thread.SubjectEntityId}.",
                    Category = "Discussion",
                    CreatedAtUtc = DateTime.UtcNow
                };
                await comms.AddNotificationAsync(message, ct);
                await realtime.PublishEmployeeNotificationAsync(mentioned, message, ct);
            }
            realtime.PublishDashboardRefreshAsync(thread.OrgUnitId.HasValue ? $"org-{thread.OrgUnitId}" : "enterprise",
                new { type = "discussionUpdated", threadId = thread.Id }, ct);
        }

        logger.LogInformation("Comment added to thread {ThreadId} by {Actor}", request.ThreadId, Actor);
        return Result<long>.Success(last?.Id ?? 0);
    }

    public async Task<Result> Handle(EditDiscussionCommentCommand request, CancellationToken ct)
    {
        var comment = await repo.FindCommentAsync(request.CommentId, ct);
        if (comment is null) return Result.Failure("Comment not found.");
        var res = comment.Edit(Actor, request.Body);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(LockDiscussionThreadCommand request, CancellationToken ct)
    {
        var thread = await repo.FindThreadAsync(request.ThreadId, ct);
        if (thread is null) return Result.Failure("Discussion thread not found.");
        if (request.Lock) thread.Lock(Actor); else thread.Unlock(Actor);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public Task<DiscussionThread?> Handle(GetDiscussionThreadQuery request, CancellationToken ct) =>
        repo.FindThreadAsync(request.ThreadId, ct);

    public Task<DiscussionThread?> Handle(FindDiscussionForSubjectQuery request, CancellationToken ct) =>
        repo.FindThreadForSubjectAsync(request.SubjectType, request.SubjectEntityId, ct);

    public Task<PagedResult<DiscussionThread>> Handle(SearchDiscussionsQuery request, CancellationToken ct) =>
        repo.SearchThreadsAsync(request.Filter, request.SubjectType, request.SubjectEntityId, ct);
}
