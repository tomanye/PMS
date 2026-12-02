using BSC.Application.Abstractions;
using BSC.Application.Common;
using BSC.Application.Eligibility;
using BSC.Domain.Evaluation;
using BSC.Domain.Pip;
using BSC.Shared;
using MediatR;

namespace BSC.Application.Evaluation
{
    public interface IEvaluationRepository
    {
        Task<PerformanceEvaluation?> FindAsync(long evaluationId, CancellationToken ct = default);
        Task AddAsync(PerformanceEvaluation eval, CancellationToken ct = default);
    }

    public sealed record EvaluateEmployeeKpisCommand(
        string EmployeeId,
        long OrgUnitId,
        string CostCenter,
        long ReportingPeriodId,
        decimal KpiCompositePercent,
        decimal CompetencyScoreOutOf5) : ICommand<long>, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.AppraisalsCreate;
    }

    public sealed class EvaluateEmployeeKpisHandler(
        IEvaluationRepository repo,
        IBscEligibilityRepository eligibilityRepo,
        IUnitOfWork uow) : IRequestHandler<EvaluateEmployeeKpisCommand, Result<long>>
    {
        public async Task<Result<long>> Handle(EvaluateEmployeeKpisCommand request, CancellationToken ct)
        {
            var empRes = EmployeeId.Create(request.EmployeeId);
            if (empRes.IsFailure) return Result<long>.Failure(empRes.Error!);

            var eligibility = await eligibilityRepo.FindByEmployeeAndPeriodAsync(empRes.Value.Value, request.ReportingPeriodId, ct);
            decimal prorationFactor = 1.0000m;
            if (eligibility is not null)
            {
                var guard = eligibility.EnsureEditableForScoring();
                if (guard.IsFailure) return Result<long>.Failure(guard.Error!);
                prorationFactor = eligibility.ProratedWeightFactor;
            }

            var evalRes = PerformanceEvaluation.Create(
                empRes.Value.Value, request.OrgUnitId, request.ReportingPeriodId,
                request.KpiCompositePercent, request.CompetencyScoreOutOf5, prorationFactor);

            if (evalRes.IsFailure) return Result<long>.Failure(evalRes.Error!);
            await repo.AddAsync(evalRes.Value!, ct);
            await uow.SaveChangesAsync(ct);
            return Result<long>.Success(evalRes.Value!.Id);
        }
    }

    public sealed record ApproveEvaluationSecondLineCommand(long EvaluationId, string CostCenter) : ICommand, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.AppraisalsApprove;
    }

    public sealed class ApproveEvaluationSecondLineHandler(
        IEvaluationRepository repo,
        IBscEligibilityRepository eligibilityRepo,
        IUnitOfWork uow,
        ICurrentUserContext currentUser,
        IPublisher publisher) : IRequestHandler<ApproveEvaluationSecondLineCommand, Result>
    {
        public async Task<Result> Handle(ApproveEvaluationSecondLineCommand request, CancellationToken ct)
        {
            var eval = await repo.FindAsync(request.EvaluationId, ct);
            if (eval is null) return Result.Failure("Evaluation not found.");

            var eligibility = await eligibilityRepo.FindByEmployeeAndPeriodAsync(eval.EmployeeId, eval.ReportingPeriodId, ct);
            if (eligibility is not null)
            {
                var guard = eligibility.EnsureEditableForScoring();
                if (guard.IsFailure) return guard;
            }

            var res = eval.ApproveAndLock(currentUser.EmployeeId.Value);
            if (res.IsFailure) return res;

            await uow.SaveChangesAsync(ct);

            if (eval.Bucket207010 == PerformanceBucket207010.Bottom10)
            {
                await publisher.Publish(new LowPerformerEvaluatedIntegrationEvent(
                    eval.Id, eval.EmployeeId, eval.OrgUnitId, request.CostCenter,
                    eval.FinalScoreOutOf5, eval.SupervisorId ?? currentUser.EmployeeId.Value), ct);
            }
            return Result.Success();
        }
    }

    public sealed record RevertEvaluationCommand(long EvaluationId, string Reason) : ICommand, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.AppraisalsReject;
    }

    public sealed class RevertEvaluationHandler(
        IEvaluationRepository repo,
        IUnitOfWork uow,
        ICurrentUserContext currentUser) : IRequestHandler<RevertEvaluationCommand, Result>
    {
        public async Task<Result> Handle(RevertEvaluationCommand request, CancellationToken ct)
        {
            var eval = await repo.FindAsync(request.EvaluationId, ct);
            if (eval is null) return Result.Failure("Evaluation not found.");

            var res = eval.RevertByHr(currentUser.EmployeeId.Value, request.Reason);
            if (res.IsFailure) return res;

            await uow.SaveChangesAsync(ct);
            return Result.Success();
        }
    }
}

namespace BSC.Application.Pip
{
    public interface IPipRepository
    {
        Task<IReadOnlyList<PipPlan>> ListByEmployeeAsync(string? employeeId, CancellationToken ct = default);
        Task<PipPlan?> FindAsync(long pipId, CancellationToken ct = default);
        Task AddAsync(PipPlan pip, CancellationToken ct = default);
    }

    public sealed record CreatePipCommand(
        string EmployeeId,
        long OrgUnitId,
        string CostCenter,
        SemiAnnualPeriod Period,
        string DeficiencySummary,
        string CoachingObjective,
        long? SourceEvaluationId = null) : ICommand<long>, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.PipCreate;
    }

    public sealed class CreatePipHandler(
        IPipRepository repo,
        IUnitOfWork uow,
        ICurrentUserContext currentUser) : IRequestHandler<CreatePipCommand, Result<long>>
    {
        public async Task<Result<long>> Handle(CreatePipCommand request, CancellationToken ct)
        {
            var fy = FiscalYearRange.FromDate(DateOnly.FromDateTime(DateTime.UtcNow));
            var res = PipPlan.Create(request.EmployeeId, request.OrgUnitId, request.CostCenter, fy, request.Period,
                currentUser.EmployeeId.Value, request.DeficiencySummary, request.CoachingObjective, request.SourceEvaluationId);

            if (res.IsFailure) return Result<long>.Failure(res.Error!);
            await repo.AddAsync(res.Value!, ct);
            await uow.SaveChangesAsync(ct);
            return Result<long>.Success(res.Value!.Id);
        }
    }

    public sealed record ApprovePipByEmployeeCommand(long PipId) : ICommand, IRequirePermission
    {
        public string RequiredPermission => BscPermissions.PipUpdate;
    }

    public sealed class ApprovePipByEmployeeHandler(IPipRepository repo, IUnitOfWork uow, ICurrentUserContext currentUser)
        : IRequestHandler<ApprovePipByEmployeeCommand, Result>
    {
        public async Task<Result> Handle(ApprovePipByEmployeeCommand request, CancellationToken ct)
        {
            var pip = await repo.FindAsync(request.PipId, ct);
            if (pip is null) return Result.Failure("PIP plan not found.");
            var res = pip.ApproveByEmployee(currentUser.EmployeeId.Value);
            if (res.IsFailure) return res;
            await uow.SaveChangesAsync(ct);
            return Result.Success();
        }
    }

    public sealed class LowPerformerEvaluatedPipHandler(IPipRepository repo, IUnitOfWork uow)
        : INotificationHandler<LowPerformerEvaluatedIntegrationEvent>
    {
        public async Task Handle(LowPerformerEvaluatedIntegrationEvent notification, CancellationToken ct)
        {
            var fy = FiscalYearRange.FromDate(DateOnly.FromDateTime(DateTime.UtcNow));
            var pip = PipPlan.Create(
                notification.EmployeeId, notification.OrgUnitId, notification.CostCenter,
                fy, SemiAnnualPeriod.First, notification.SupervisorId,
                $"Auto-triggered from Bottom-10% evaluation #{notification.EvaluationId} (Score {notification.FinalScoreOutOf5:F2}/5.00).",
                "Raise KPI achievement >= 80% within 90 days.",
                notification.EvaluationId);

            if (pip.IsSuccess)
            {
                await repo.AddAsync(pip.Value!, ct);
                await uow.SaveChangesAsync(ct);
            }
        }
    }
}
