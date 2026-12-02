using BSC.Application.Abstractions;
using BSC.Application.Communications;
using BSC.Domain.ContinuousReview;
using BSC.Domain.Evaluation;
using BSC.Domain.Governance;
using BSC.Shared;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BSC.Application.Experience;

public interface IEmployeeExperienceRepository
{
    Task<PagedResult<EmployeeCheckIn>> SearchCheckInsAsync(ListQueryRequest query, string? employeeId, long? orgUnitId, CancellationToken ct = default);
    Task<EmployeeCheckIn?> FindCheckInAsync(long id, CancellationToken ct = default);
    Task AddCheckInAsync(EmployeeCheckIn checkIn, CancellationToken ct = default);

    Task<IReadOnlyList<CompetencyCatalogItem>> ListCompetenciesAsync(bool includeInactive = false, CancellationToken ct = default);
    Task<CompetencyCatalogItem?> FindCompetencyAsync(long id, CancellationToken ct = default);
    Task<bool> CompetencyCodeExistsAsync(string code, CancellationToken ct = default);
    Task AddCompetencyAsync(CompetencyCatalogItem item, CancellationToken ct = default);

    Task<IReadOnlyList<CompetencyRating>> ListCompetencyRatingsAsync(string employeeId, long reportingPeriodId, CancellationToken ct = default);
    Task AddCompetencyRatingAsync(CompetencyRating rating, CancellationToken ct = default);

    Task<PagedResult<IndividualDevelopmentPlan>> SearchIdpsAsync(ListQueryRequest query, string? employeeId, IndividualDevelopmentPlanStatus? status, CancellationToken ct = default);
    Task<IndividualDevelopmentPlan?> FindIdpAsync(long id, CancellationToken ct = default);
    Task AddIdpAsync(IndividualDevelopmentPlan plan, CancellationToken ct = default);

    Task<IReadOnlyList<RecognitionAward>> ListRecognitionAsync(string? employeeId, int take = 200, CancellationToken ct = default);
    Task AddRecognitionAsync(RecognitionAward award, CancellationToken ct = default);

    Task<PagedResult<CalibrationSession>> SearchCalibrationSessionsAsync(ListQueryRequest query, CancellationToken ct = default);
    Task<CalibrationSession?> FindCalibrationSessionAsync(long id, CancellationToken ct = default);
    Task AddCalibrationSessionAsync(CalibrationSession session, CancellationToken ct = default);
    Task<PerformanceEvaluation?> FindEvaluationAsync(long evaluationId, CancellationToken ct = default);
}

// ---------------------------------------------------------------------------
// Check-ins
// ---------------------------------------------------------------------------

public sealed record SubmitCheckInCommand(
    string? ManagerEmployeeId, long OrgUnitId, DateOnly CheckInDate, string PeriodLabel,
    CheckInMood Mood, string WinsSummary, string ChallengesSummary, string? SupportNeeded)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.CheckInsCreate; }

public sealed class SubmitCheckInValidator : AbstractValidator<SubmitCheckInCommand>
{
    public SubmitCheckInValidator()
    {
        RuleFor(x => x.OrgUnitId).GreaterThan(0);
        RuleFor(x => x.WinsSummary).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.ChallengesSummary).NotEmpty().MaximumLength(1000);
        RuleFor(x => x.PeriodLabel).MaximumLength(60);
    }
}

public sealed record RespondToCheckInCommand(long CheckInId, string Response, IReadOnlyList<CheckInFollowUpInput>? FollowUps = null)
    : ICommand, IRequirePermission { public string RequiredPermission => BscPermissions.CheckInsRespond; }

public sealed record CheckInFollowUpInput(string Action, DateOnly? DueDate);

public sealed record CloseCheckInCommand(long CheckInId) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.CheckInsRespond; }

public sealed record SearchCheckInsQuery(ListQueryRequest Filter, string? EmployeeId = null, long? OrgUnitId = null)
    : IQuery<PagedResult<EmployeeCheckIn>>, IRequirePermission { public string RequiredPermission => BscPermissions.CheckInsRead; }

// ---------------------------------------------------------------------------
// Competencies
// ---------------------------------------------------------------------------

public sealed record CreateCompetencyCommand(string Code, string Name, string? NameAm, string Cluster, string Description)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.CompetenciesManage; }

public sealed class CreateCompetencyValidator : AbstractValidator<CreateCompetencyCommand>
{
    public CreateCompetencyValidator()
    {
        RuleFor(x => x.Code).NotEmpty().MaximumLength(24);
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Description).NotEmpty().MaximumLength(1000);
    }
}

public sealed record RateCompetencyCommand(string EmployeeId, long ReportingPeriodId, long CompetencyId, decimal RatingOutOf5, string? Comments)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.CompetenciesRate; }

public sealed class RateCompetencyValidator : AbstractValidator<RateCompetencyCommand>
{
    public RateCompetencyValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.ReportingPeriodId).GreaterThan(0);
        RuleFor(x => x.CompetencyId).GreaterThan(0);
        RuleFor(x => x.RatingOutOf5).InclusiveBetween(1m, 5m);
    }
}

public sealed record ListCompetenciesQuery(bool IncludeInactive = false)
    : IQuery<IReadOnlyList<CompetencyCatalogItem>>, IRequirePermission { public string RequiredPermission => BscPermissions.CompetenciesRead; }

public sealed record GetCompetencyProfileQuery(string EmployeeId, long ReportingPeriodId)
    : IQuery<IReadOnlyList<CompetencyRating>>, IRequirePermission { public string RequiredPermission => BscPermissions.CompetenciesRead; }

// ---------------------------------------------------------------------------
// IDPs
// ---------------------------------------------------------------------------

public sealed record CreateIdpCommand(
    string EmployeeId, string? ManagerEmployeeId, string? MentorEmployeeId, long? CompetencyId,
    string FiscalYearLabel, string DevelopmentGoal, string PlannedActions, DateOnly? TargetDate)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.IdpManage; }

public sealed class CreateIdpValidator : AbstractValidator<CreateIdpCommand>
{
    public CreateIdpValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.FiscalYearLabel).NotEmpty().MaximumLength(80);
        RuleFor(x => x.DevelopmentGoal).NotEmpty().MaximumLength(500);
        RuleFor(x => x.PlannedActions).NotEmpty().MaximumLength(2000);
    }
}

public sealed record UpdateIdpProgressCommand(long IdpId, decimal ProgressPercent, string? Notes) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.IdpManage; }

public sealed record ActivateIdpCommand(long IdpId) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.IdpManage; }

public sealed record CancelIdpCommand(long IdpId, string? Reason) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.IdpManage; }

public sealed record SearchIdpsQuery(ListQueryRequest Filter, string? EmployeeId = null, IndividualDevelopmentPlanStatus? Status = null)
    : IQuery<PagedResult<IndividualDevelopmentPlan>>, IRequirePermission { public string RequiredPermission => BscPermissions.IdpRead; }

// ---------------------------------------------------------------------------
// Recognition
// ---------------------------------------------------------------------------

public sealed record GiveRecognitionCommand(string EmployeeId, RecognitionAwardType AwardType, int Points, string Citation)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.RecognitionCreate; }

public sealed class GiveRecognitionValidator : AbstractValidator<GiveRecognitionCommand>
{
    public GiveRecognitionValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.Points).InclusiveBetween(0, 1000);
        RuleFor(x => x.Citation).NotEmpty().MaximumLength(500);
    }
}

public sealed record ListRecognitionQuery(string? EmployeeId = null) : IQuery<IReadOnlyList<RecognitionAward>>, IRequirePermission
{ public string RequiredPermission => BscPermissions.RecognitionRead; }

// ---------------------------------------------------------------------------
// Calibration
// ---------------------------------------------------------------------------

public sealed record CreateCalibrationSessionCommand(string SessionName, long ReportingPeriodId, long OrgUnitId, string FacilitatorEmployeeId, DateTime ScheduledAtUtc)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.CalibrationManage; }

public sealed class CreateCalibrationSessionValidator : AbstractValidator<CreateCalibrationSessionCommand>
{
    public CreateCalibrationSessionValidator()
    {
        RuleFor(x => x.SessionName).NotEmpty().MaximumLength(150);
        RuleFor(x => x.ReportingPeriodId).GreaterThan(0);
        RuleFor(x => x.OrgUnitId).GreaterThan(0);
        RuleFor(x => x.FacilitatorEmployeeId).NotEmpty();
    }
}

public sealed record StartCalibrationSessionCommand(long SessionId) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.CalibrationManage; }

public sealed record AddCalibrationAdjustmentCommand(long SessionId, long EvaluationId, decimal OriginalScoreOutOf5, decimal AdjustedScoreOutOf5, string Justification)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.CalibrationManage; }

public sealed record CompleteCalibrationSessionCommand(long SessionId, string? Notes) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.CalibrationManage; }

public sealed record SearchCalibrationSessionsQuery(ListQueryRequest Filter)
    : IQuery<PagedResult<CalibrationSession>>, IRequirePermission { public string RequiredPermission => BscPermissions.CalibrationRead; }

// ---------------------------------------------------------------------------
// Handlers
// ---------------------------------------------------------------------------

public sealed class CheckInHandlers(
    IEmployeeExperienceRepository repo, IUnitOfWork uow, ICurrentUserContext currentUser,
    ICommunicationsRepository comms, IRealtimeNotificationPublisher realtime, IMetricsCollector metrics)
    : IRequestHandler<SubmitCheckInCommand, Result<long>>,
      IRequestHandler<RespondToCheckInCommand, Result>,
      IRequestHandler<CloseCheckInCommand, Result>,
      IRequestHandler<SearchCheckInsQuery, PagedResult<EmployeeCheckIn>>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result<long>> Handle(SubmitCheckInCommand request, CancellationToken ct)
    {
        var res = EmployeeCheckIn.Create(Actor, request.ManagerEmployeeId, request.OrgUnitId, request.CheckInDate,
            request.PeriodLabel, request.Mood, request.WinsSummary, request.ChallengesSummary, request.SupportNeeded, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddCheckInAsync(res.Value!, ct);
        metrics.CheckInSubmitted(request.Mood);
        await uow.SaveChangesAsync(ct);

        if (res.Value!.ManagerEmployeeId is not null)
        {
            var message = new NotificationMessage
            {
                RecipientEmployeeId = res.Value!.ManagerEmployeeId,
                Title = "New check-in submitted",
                Message = $"{Actor} submitted a continuous check-in ({res.Value!.PeriodLabel}).",
                Category = "CheckIns",
                CreatedAtUtc = DateTime.UtcNow
            };
            await comms.AddNotificationAsync(message, ct);
            await realtime.PublishEmployeeNotificationAsync(res.Value!.ManagerEmployeeId, message, ct);
        }
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result> Handle(RespondToCheckInCommand request, CancellationToken ct)
    {
        var checkIn = await repo.FindCheckInAsync(request.CheckInId, ct);
        if (checkIn is null) return Result.Failure("Check-in not found.");
        var res = checkIn.Respond(Actor, request.Response, Actor);
        if (res.IsFailure) return res;
        foreach (var fu in request.FollowUps ?? [])
        {
            var add = checkIn.AddFollowUp(Actor, fu.Action, fu.DueDate, Actor);
            if (add.IsFailure) return add;
        }
        await uow.SaveChangesAsync(ct);

        var message = new NotificationMessage
        {
            RecipientEmployeeId = checkIn.EmployeeId,
            Title = "Your check-in received a response",
            Message = $"Your manager responded to your {checkIn.PeriodLabel} check-in.",
            Category = "CheckIns",
            CreatedAtUtc = DateTime.UtcNow
        };
        await comms.AddNotificationAsync(message, ct);
        await realtime.PublishEmployeeNotificationAsync(checkIn.EmployeeId, message, ct);
        return Result.Success();
    }

    public async Task<Result> Handle(CloseCheckInCommand request, CancellationToken ct)
    {
        var checkIn = await repo.FindCheckInAsync(request.CheckInId, ct);
        if (checkIn is null) return Result.Failure("Check-in not found.");
        var res = checkIn.Close(Actor);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public Task<PagedResult<EmployeeCheckIn>> Handle(SearchCheckInsQuery request, CancellationToken ct) =>
        repo.SearchCheckInsAsync(request.Filter, request.EmployeeId, request.OrgUnitId, ct);
}

public sealed class CompetencyHandlers(
    IEmployeeExperienceRepository repo, IUnitOfWork uow, ICurrentUserContext currentUser)
    : IRequestHandler<CreateCompetencyCommand, Result<long>>,
      IRequestHandler<RateCompetencyCommand, Result<long>>,
      IRequestHandler<ListCompetenciesQuery, IReadOnlyList<CompetencyCatalogItem>>,
      IRequestHandler<GetCompetencyProfileQuery, IReadOnlyList<CompetencyRating>>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result<long>> Handle(CreateCompetencyCommand request, CancellationToken ct)
    {
        if (await repo.CompetencyCodeExistsAsync(request.Code.Trim(), ct))
            return Result<long>.Failure($"Competency code '{request.Code.Trim().ToUpperInvariant()}' already exists.");
        var res = CompetencyCatalogItem.Create(request.Code, request.Name, request.NameAm, request.Cluster, request.Description, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddCompetencyAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result<long>> Handle(RateCompetencyCommand request, CancellationToken ct)
    {
        if (await repo.FindCompetencyAsync(request.CompetencyId, ct) is null)
            return Result<long>.Failure("Competency not found in the catalog.");
        var res = CompetencyRating.Create(request.EmployeeId, request.ReportingPeriodId, request.CompetencyId,
            request.RatingOutOf5, Actor, request.Comments);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddCompetencyRatingAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }

    public Task<IReadOnlyList<CompetencyCatalogItem>> Handle(ListCompetenciesQuery request, CancellationToken ct) =>
        repo.ListCompetenciesAsync(request.IncludeInactive, ct);

    public Task<IReadOnlyList<CompetencyRating>> Handle(GetCompetencyProfileQuery request, CancellationToken ct) =>
        repo.ListCompetencyRatingsAsync(request.EmployeeId, request.ReportingPeriodId, ct);
}

public sealed class IdpHandlers(
    IEmployeeExperienceRepository repo, IUnitOfWork uow, ICurrentUserContext currentUser)
    : IRequestHandler<CreateIdpCommand, Result<long>>,
      IRequestHandler<UpdateIdpProgressCommand, Result>,
      IRequestHandler<ActivateIdpCommand, Result>,
      IRequestHandler<CancelIdpCommand, Result>,
      IRequestHandler<SearchIdpsQuery, PagedResult<IndividualDevelopmentPlan>>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result<long>> Handle(CreateIdpCommand request, CancellationToken ct)
    {
        var res = IndividualDevelopmentPlan.Create(request.EmployeeId, request.ManagerEmployeeId, request.MentorEmployeeId,
            request.CompetencyId, request.FiscalYearLabel, request.DevelopmentGoal, request.PlannedActions, request.TargetDate, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddIdpAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result> Handle(UpdateIdpProgressCommand request, CancellationToken ct)
    {
        var plan = await repo.FindIdpAsync(request.IdpId, ct);
        if (plan is null) return Result.Failure("Development plan not found.");
        var res = plan.UpdateProgress(request.ProgressPercent, request.Notes, Actor);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(ActivateIdpCommand request, CancellationToken ct)
    {
        var plan = await repo.FindIdpAsync(request.IdpId, ct);
        if (plan is null) return Result.Failure("Development plan not found.");
        var res = plan.Activate(Actor);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result> Handle(CancelIdpCommand request, CancellationToken ct)
    {
        var plan = await repo.FindIdpAsync(request.IdpId, ct);
        if (plan is null) return Result.Failure("Development plan not found.");
        var res = plan.Cancel(Actor, request.Reason);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public Task<PagedResult<IndividualDevelopmentPlan>> Handle(SearchIdpsQuery request, CancellationToken ct) =>
        repo.SearchIdpsAsync(request.Filter, request.EmployeeId, request.Status, ct);
}

public sealed class RecognitionHandlers(
    IEmployeeExperienceRepository repo, IUnitOfWork uow, ICurrentUserContext currentUser,
    ICommunicationsRepository comms, IRealtimeNotificationPublisher realtime)
    : IRequestHandler<GiveRecognitionCommand, Result<long>>,
      IRequestHandler<ListRecognitionQuery, IReadOnlyList<RecognitionAward>>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result<long>> Handle(GiveRecognitionCommand request, CancellationToken ct)
    {
        var res = RecognitionAward.Create(request.EmployeeId, Actor, request.AwardType, request.Points, request.Citation);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddRecognitionAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);

        var message = new NotificationMessage
        {
            RecipientEmployeeId = request.EmployeeId,
            Title = "Recognition received",
            Message = $"{Actor} recognized you: {request.Citation}",
            Category = "Recognition",
            CreatedAtUtc = DateTime.UtcNow
        };
        await comms.AddNotificationAsync(message, ct);
        await realtime.PublishEmployeeNotificationAsync(request.EmployeeId, message, ct);
        return Result<long>.Success(res.Value!.Id);
    }

    public Task<IReadOnlyList<RecognitionAward>> Handle(ListRecognitionQuery request, CancellationToken ct) =>
        repo.ListRecognitionAsync(request.EmployeeId, 200, ct);
}

public sealed class CalibrationHandlers(
    IEmployeeExperienceRepository repo, IUnitOfWork uow, ICurrentUserContext currentUser, ILogger<CalibrationHandlers> logger)
    : IRequestHandler<CreateCalibrationSessionCommand, Result<long>>,
      IRequestHandler<StartCalibrationSessionCommand, Result>,
      IRequestHandler<AddCalibrationAdjustmentCommand, Result<long>>,
      IRequestHandler<CompleteCalibrationSessionCommand, Result>,
      IRequestHandler<SearchCalibrationSessionsQuery, PagedResult<CalibrationSession>>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result<long>> Handle(CreateCalibrationSessionCommand request, CancellationToken ct)
    {
        var res = CalibrationSession.Create(request.SessionName, request.ReportingPeriodId, request.OrgUnitId,
            request.FacilitatorEmployeeId, request.ScheduledAtUtc, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddCalibrationSessionAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result> Handle(StartCalibrationSessionCommand request, CancellationToken ct)
    {
        var session = await repo.FindCalibrationSessionAsync(request.SessionId, ct);
        if (session is null) return Result.Failure("Calibration session not found.");
        var res = session.Start(Actor);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<long>> Handle(AddCalibrationAdjustmentCommand request, CancellationToken ct)
    {
        var session = await repo.FindCalibrationSessionAsync(request.SessionId, ct);
        if (session is null) return Result<long>.Failure("Calibration session not found.");
        var evaluation = await repo.FindEvaluationAsync(request.EvaluationId, ct);
        if (evaluation is null) return Result<long>.Failure("The referenced evaluation does not exist.");
        if (evaluation.IsLockedApproved) return Result<long>.Failure("Locked (approved) evaluations cannot be calibrated.");

        var res = session.AddAdjustment(request.EvaluationId, request.OriginalScoreOutOf5, request.AdjustedScoreOutOf5, request.Justification, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await uow.SaveChangesAsync(ct);

        // Apply the calibrated score to the evaluation itself.
        evaluation.ApplyCalibratedScore(request.AdjustedScoreOutOf5, Actor);
        await uow.SaveChangesAsync(ct);
        logger.LogInformation("Calibration: evaluation {EvaluationId} adjusted from {Original} to {Adjusted} in session {SessionId}",
            request.EvaluationId, request.OriginalScoreOutOf5, request.AdjustedScoreOutOf5, session.Id);
        return Result<long>.Success(session.Adjustments.Last().Id);
    }

    public async Task<Result> Handle(CompleteCalibrationSessionCommand request, CancellationToken ct)
    {
        var session = await repo.FindCalibrationSessionAsync(request.SessionId, ct);
        if (session is null) return Result.Failure("Calibration session not found.");
        var res = session.Complete(Actor, request.Notes);
        if (res.IsFailure) return res;
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public Task<PagedResult<CalibrationSession>> Handle(SearchCalibrationSessionsQuery request, CancellationToken ct) =>
        repo.SearchCalibrationSessionsAsync(request.Filter, ct);
}
