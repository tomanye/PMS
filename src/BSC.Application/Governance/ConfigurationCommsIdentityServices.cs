using BSC.Application.Abstractions;
using BSC.Application.Common;
using BSC.Domain.Configuration;
using BSC.Domain.Governance;
using BSC.Domain.Scorecard;
using BSC.Shared;
using FluentValidation;
using MediatR;

namespace BSC.Application.Configuration
{
    public interface IConfigurationRepository
    {
        Task<IReadOnlyList<RatingScaleBand>> ListRatingBandsAsync(CancellationToken ct = default);
        Task<RatingScaleBand?> FindRatingBandByScoreAsync(int score, CancellationToken ct = default);
        void RemoveRatingBand(RatingScaleBand band);

        Task<IReadOnlyList<StandardObjectiveCatalog>> ListStandardObjectivesAsync(CancellationToken ct = default);
        Task<StandardObjectiveCatalog?> FindStandardObjectiveAsync(long id, CancellationToken ct = default);
        void RemoveStandardObjective(StandardObjectiveCatalog item);

        Task<IReadOnlyList<StandardKpiCatalog>> ListStandardKpisAsync(CancellationToken ct = default);
        Task<StandardKpiCatalog?> FindStandardKpiAsync(long id, CancellationToken ct = default);
        void RemoveStandardKpi(StandardKpiCatalog item);

        Task<ReportingPeriod?> FindReportingPeriodAsync(long id, CancellationToken ct = default);
        Task AddReportingPeriodAsync(ReportingPeriod period, CancellationToken ct = default);
        Task<int> CountPeriodRecordsAsync(long periodId, CancellationToken ct = default);
        void RemoveReportingPeriod(ReportingPeriod period);

        Task UpsertRatingBandAsync(RatingScaleBand band, CancellationToken ct = default);
        Task AddStandardObjectiveAsync(StandardObjectiveCatalog item, CancellationToken ct = default);
        Task AddStandardKpiAsync(StandardKpiCatalog item, CancellationToken ct = default);
    }

    public sealed record CreateReportingPeriodCommand(string Code, string Name, CycleFrequency Frequency, string FiscalYearLabel, DateOnly StartDate, DateOnly EndDate) : ICommand<long>, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.GovernanceCreate;
    }
    public sealed record UpdateReportingPeriodCommand(long Id, string Name, CycleFrequency Frequency, string FiscalYearLabel, DateOnly StartDate, DateOnly EndDate, bool IsClosed) : ICommand, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.GovernanceUpdate;
    }
    public sealed record DeleteReportingPeriodCommand(long Id) : ICommand, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.GovernanceDelete;
    }

    public sealed class CreateReportingPeriodValidator : AbstractValidator<CreateReportingPeriodCommand>
    {
        public CreateReportingPeriodValidator()
        {
            RuleFor(x => x.Code).NotEmpty().MaximumLength(32);
            RuleFor(x => x.Name).NotEmpty().MaximumLength(150);
            RuleFor(x => x.FiscalYearLabel).NotEmpty().MaximumLength(40);
            RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate);
        }
    }

    public sealed class GovernanceCrudHandlers(IConfigurationRepository repo, IUnitOfWork uow, ICurrentUserContext currentUser) :
        IRequestHandler<CreateReportingPeriodCommand, Result<long>>,
        IRequestHandler<UpdateReportingPeriodCommand, Result>,
        IRequestHandler<DeleteReportingPeriodCommand, Result>
    {
        public async Task<Result<long>> Handle(CreateReportingPeriodCommand request, CancellationToken ct)
        {
            var res = ReportingPeriod.Create(request.Code, request.Name, request.Frequency, request.FiscalYearLabel, request.StartDate, request.EndDate);
            if (res.IsFailure) return Result<long>.Failure(res.Error!);
            await repo.AddReportingPeriodAsync(res.Value!, ct);
            await uow.SaveChangesAsync(ct);
            return Result<long>.Success(res.Value!.Id);
        }

        public async Task<Result> Handle(UpdateReportingPeriodCommand request, CancellationToken ct)
        {
            var period = await repo.FindReportingPeriodAsync(request.Id, ct);
            if (period is null) return Result.Failure("Reporting period not found.");
            var res = period.Update(request.Name, request.Frequency, request.FiscalYearLabel, request.StartDate, request.EndDate, request.IsClosed, currentUser.EmployeeId.Value);
            if (res.IsFailure) return res;
            await uow.SaveChangesAsync(ct);
            return Result.Success();
        }

        public async Task<Result> Handle(DeleteReportingPeriodCommand request, CancellationToken ct)
        {
            var period = await repo.FindReportingPeriodAsync(request.Id, ct);
            if (period is null) return Result.Failure("Reporting period not found.");
            var refs = await repo.CountPeriodRecordsAsync(request.Id, ct);
            if (refs > 0)
                return Result.Failure($"Cannot delete period '{period.Code}' because {refs} KPI performance record(s) reference it.");
            repo.RemoveReportingPeriod(period);
            await uow.SaveChangesAsync(ct);
            return Result.Success();
        }
    }

    public sealed record SaveRatingScaleBandCommand(int Score, decimal? MinPercentInclusive, decimal? MaxPercentInclusive, string Label, string ColorHex) : ICommand, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.GovernanceUpdate;
    }

    public sealed class SaveRatingScaleBandHandler(IConfigurationRepository repo, IUnitOfWork uow)
        : IRequestHandler<SaveRatingScaleBandCommand, Result>
    {
        public async Task<Result> Handle(SaveRatingScaleBandCommand request, CancellationToken ct)
        {
            if (request.Score is < 1 or > 5) return Result.Failure("Rating band score must be between 1 and 5.");
            if (string.IsNullOrWhiteSpace(request.Label)) return Result.Failure("Rating band label is required.");
            if (request.MinPercentInclusive.HasValue && request.MaxPercentInclusive.HasValue && request.MaxPercentInclusive < request.MinPercentInclusive)
                return Result.Failure("MaxPercentInclusive cannot be less than MinPercentInclusive.");

            var band = new RatingScaleBand
            {
                Score = request.Score,
                MinPercentInclusive = request.MinPercentInclusive,
                MaxPercentInclusive = request.MaxPercentInclusive,
                Label = request.Label.Trim(),
                ColorHex = string.IsNullOrWhiteSpace(request.ColorHex) ? "#2563eb" : request.ColorHex.Trim()
            };
            await repo.UpsertRatingBandAsync(band, ct);
            await uow.SaveChangesAsync(ct);
            return Result.Success();
        }
    }

    public sealed record DeleteRatingScaleBandCommand(int Score) : ICommand, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.GovernanceDelete;
    }

    public sealed class DeleteRatingScaleBandHandler(IConfigurationRepository repo, IUnitOfWork uow)
        : IRequestHandler<DeleteRatingScaleBandCommand, Result>
    {
        public async Task<Result> Handle(DeleteRatingScaleBandCommand request, CancellationToken ct)
        {
            var band = await repo.FindRatingBandByScoreAsync(request.Score, ct);
            if (band is null) return Result.Failure("Rating scale band not found.");
            repo.RemoveRatingBand(band);
            await uow.SaveChangesAsync(ct);
            return Result.Success();
        }
    }

    public sealed record AddStandardObjectiveCommand(string Perspective, string StrategicTheme, string ObjectiveName, string? Description) : ICommand<long>, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.GovernanceCreate;
    }

    public sealed class AddStandardObjectiveHandler(IConfigurationRepository repo, IUnitOfWork uow)
        : IRequestHandler<AddStandardObjectiveCommand, Result<long>>
    {
        public async Task<Result<long>> Handle(AddStandardObjectiveCommand request, CancellationToken ct)
        {
            var item = StandardObjectiveCatalog.Create(request.Perspective, request.StrategicTheme, request.ObjectiveName, request.Description);
            await repo.AddStandardObjectiveAsync(item, ct);
            await uow.SaveChangesAsync(ct);
            return Result<long>.Success(item.Id);
        }
    }

    public sealed record UpdateStandardObjectiveCommand(long Id, string Perspective, string StrategicTheme, string ObjectiveName, string? Description) : ICommand, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.GovernanceUpdate;
    }

    public sealed class UpdateStandardObjectiveHandler(IConfigurationRepository repo, IUnitOfWork uow, ICurrentUserContext currentUser)
        : IRequestHandler<UpdateStandardObjectiveCommand, Result>
    {
        public async Task<Result> Handle(UpdateStandardObjectiveCommand request, CancellationToken ct)
        {
            var item = await repo.FindStandardObjectiveAsync(request.Id, ct);
            if (item is null) return Result.Failure("Standard objective not found.");
            var res = item.Update(request.Perspective, request.StrategicTheme, request.ObjectiveName, request.Description, currentUser.EmployeeId.Value);
            if (res.IsFailure) return res;
            await uow.SaveChangesAsync(ct);
            return Result.Success();
        }
    }

    public sealed record DeleteStandardObjectiveCommand(long Id) : ICommand, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.GovernanceDelete;
    }

    public sealed class DeleteStandardObjectiveHandler(IConfigurationRepository repo, IUnitOfWork uow)
        : IRequestHandler<DeleteStandardObjectiveCommand, Result>
    {
        public async Task<Result> Handle(DeleteStandardObjectiveCommand request, CancellationToken ct)
        {
            var item = await repo.FindStandardObjectiveAsync(request.Id, ct);
            if (item is null) return Result.Failure("Standard objective not found.");
            repo.RemoveStandardObjective(item);
            await uow.SaveChangesAsync(ct);
            return Result.Success();
        }
    }

    public sealed record AddStandardKpiCommand(string Perspective, string KpiName, string Formula, string Unit, string Frequency, string Direction, string? Description) : ICommand<long>, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.GovernanceCreate;
    }

    public sealed class AddStandardKpiHandler(IConfigurationRepository repo, IUnitOfWork uow)
        : IRequestHandler<AddStandardKpiCommand, Result<long>>
    {
        public async Task<Result<long>> Handle(AddStandardKpiCommand request, CancellationToken ct)
        {
            var item = StandardKpiCatalog.Create(request.Perspective, request.KpiName, request.Formula, request.Unit, request.Frequency, request.Direction, request.Description);
            await repo.AddStandardKpiAsync(item, ct);
            await uow.SaveChangesAsync(ct);
            return Result<long>.Success(item.Id);
        }
    }

    public sealed record UpdateStandardKpiCommand(long Id, string Perspective, string KpiName, string Formula, string Unit, string Frequency, string Direction, string? Description) : ICommand, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.GovernanceUpdate;
    }

    public sealed class UpdateStandardKpiHandler(IConfigurationRepository repo, IUnitOfWork uow, ICurrentUserContext currentUser)
        : IRequestHandler<UpdateStandardKpiCommand, Result>
    {
        public async Task<Result> Handle(UpdateStandardKpiCommand request, CancellationToken ct)
        {
            var item = await repo.FindStandardKpiAsync(request.Id, ct);
            if (item is null) return Result.Failure("Standard KPI not found.");
            var res = item.Update(request.Perspective, request.KpiName, request.Formula, request.Unit, request.Frequency, request.Direction, request.Description, currentUser.EmployeeId.Value);
            if (res.IsFailure) return res;
            await uow.SaveChangesAsync(ct);
            return Result.Success();
        }
    }

    public sealed record DeleteStandardKpiCommand(long Id) : ICommand, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.GovernanceDelete;
    }

    public sealed class DeleteStandardKpiHandler(IConfigurationRepository repo, IUnitOfWork uow)
        : IRequestHandler<DeleteStandardKpiCommand, Result>
    {
        public async Task<Result> Handle(DeleteStandardKpiCommand request, CancellationToken ct)
        {
            var item = await repo.FindStandardKpiAsync(request.Id, ct);
            if (item is null) return Result.Failure("Standard KPI not found.");
            repo.RemoveStandardKpi(item);
            await uow.SaveChangesAsync(ct);
            return Result.Success();
        }
    }
}

namespace BSC.Application.Communications
{
    public interface ICommunicationsRepository
    {
        Task<IReadOnlyList<NotificationMessage>> ListForEmployeeAsync(string employeeId, CancellationToken ct = default);
        Task AddNotificationAsync(NotificationMessage message, CancellationToken ct = default);
        Task MarkReadAsync(long notificationId, string employeeId, CancellationToken ct = default);
    }

    public sealed record MarkNotificationReadCommand(long NotificationId) : ICommand, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.NotificationsUpdate;
    }

    public sealed class MarkNotificationReadHandler(ICommunicationsRepository repo, IUnitOfWork uow, ICurrentUserContext currentUser)
        : IRequestHandler<MarkNotificationReadCommand, Result>
    {
        public async Task<Result> Handle(MarkNotificationReadCommand request, CancellationToken ct)
        {
            await repo.MarkReadAsync(request.NotificationId, currentUser.EmployeeId.Value, ct);
            await uow.SaveChangesAsync(ct);
            return Result.Success();
        }
    }

    public sealed class LowPerformerNotificationHandler(
        ICommunicationsRepository repo,
        IUnitOfWork uow,
        IRealtimeNotificationPublisher realtime) : INotificationHandler<LowPerformerEvaluatedIntegrationEvent>
    {
        public async Task Handle(LowPerformerEvaluatedIntegrationEvent notification, CancellationToken ct)
        {
            var msg = new NotificationMessage
            {
                RecipientEmployeeId = notification.EmployeeId,
                Title = "PIP Initiated (4-Day Acknowledgement SLA)",
                Message = $"A Performance Improvement Plan has been opened following evaluation #{notification.EvaluationId}. Please acknowledge within 4 days.",
                Category = "PIP"
            };
            await repo.AddNotificationAsync(msg, ct);
            await uow.SaveChangesAsync(ct);
            await realtime.PublishEmployeeNotificationAsync(notification.EmployeeId, msg, ct);
        }
    }
}

namespace BSC.Application.Identity
{
    public interface IIdentityAccountService
    {
        Task<Result<string>> ProvisionUserAsync(string employeeId, string fullName, string email, string roleName, long orgUnitId, string costCenter, string initialPassword, CancellationToken ct = default);
        Task<Result> UpdateUserRoleAsync(string employeeId, string newRoleName, CancellationToken ct = default);
    }

    public sealed record ProvisionUserCommand(
        string EmployeeId,
        string FullName,
        string Email,
        string RoleName,
        long OrgUnitId,
        string CostCenter,
        string InitialPassword) : ICommand<string>, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.RbacCreate;
    }

    public sealed class ProvisionUserHandler(IIdentityAccountService identityService)
        : IRequestHandler<ProvisionUserCommand, Result<string>>
    {
        public Task<Result<string>> Handle(ProvisionUserCommand request, CancellationToken ct) =>
            identityService.ProvisionUserAsync(request.EmployeeId, request.FullName, request.Email, request.RoleName, request.OrgUnitId, request.CostCenter, request.InitialPassword, ct);
    }

    public sealed record UpdateUserRoleCommand(string EmployeeId, string RoleName) : ICommand, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.RbacUpdate;
    }

    public sealed class UpdateUserRoleHandler(IIdentityAccountService identityService)
        : IRequestHandler<UpdateUserRoleCommand, Result>
    {
        public Task<Result> Handle(UpdateUserRoleCommand request, CancellationToken ct) =>
            identityService.UpdateUserRoleAsync(request.EmployeeId, request.RoleName, ct);
    }
}
