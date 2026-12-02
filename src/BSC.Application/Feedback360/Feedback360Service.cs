using BSC.Application.Abstractions;
using BSC.Domain.Evaluation;
using BSC.Shared;
using MediatR;

namespace BSC.Application.Feedback360;

public sealed record Create360CycleCommand(
    string Name,
    string SubjectEmployeeId,
    string FiscalYearLabel,
    DateTime OpensAtUtc,
    DateTime ClosesAtUtc,
    bool IsAnonymous,
    IReadOnlyList<(string? RaterEmployeeId, string RaterEmail, RaterCategory Category)> Invitations) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.Feedback360Create;
}

public sealed class Create360CycleHandler(
    IBscWriteRepository writeRepo,
    IUnitOfWork uow,
    IBackgroundJobScheduler jobs) : IRequestHandler<Create360CycleCommand, Result<long>>
{
    public async Task<Result<long>> Handle(Create360CycleCommand request, CancellationToken ct)
    {
        var cycleResult = Feedback360Cycle.Create(
            request.Name,
            request.SubjectEmployeeId,
            request.FiscalYearLabel,
            request.OpensAtUtc,
            request.ClosesAtUtc,
            request.IsAnonymous);

        if (cycleResult.IsFailure) return Result<long>.Failure(cycleResult.Error!);

        var cycle = cycleResult.Value!;
        foreach (var inv in request.Invitations)
            cycle.AddInvitation(inv.RaterEmployeeId, inv.RaterEmail, inv.Category);

        await writeRepo.AddFeedback360CycleAsync(cycle, ct);
        await uow.SaveChangesAsync(ct);

        jobs.EnqueueEvaluationReminder(cycle.Id);
        return Result<long>.Success(cycle.Id);
    }
}

public sealed record Submit360ResponseCommand(long CycleId, Guid InviteToken, decimal ScoreOutOf5, string? Comments) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.Feedback360Update;
}

public sealed class Submit360ResponseHandler(IBscWriteRepository writeRepo, IUnitOfWork uow)
    : IRequestHandler<Submit360ResponseCommand, Result>
{
    public async Task<Result> Handle(Submit360ResponseCommand request, CancellationToken ct)
    {
        var cycle = await writeRepo.FindFeedback360CycleAsync(request.CycleId, ct);
        if (cycle is null) return Result.Failure("360 feedback cycle not found.");

        var invitation = cycle.Invitations.FirstOrDefault(i => i.InviteToken == request.InviteToken);
        if (invitation is null) return Result.Failure("Invalid feedback invitation token.");

        var res = invitation.SubmitFeedback(request.ScoreOutOf5, request.Comments);
        if (res.IsFailure) return res;

        cycle.RecalculateComposite();
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
