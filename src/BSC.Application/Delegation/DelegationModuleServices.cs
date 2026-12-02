using BSC.Application.Abstractions;
using BSC.Domain.Organization;
using BSC.Shared;
using MediatR;

namespace BSC.Application.Delegation;

public interface IDelegationRepository
{
    Task<IReadOnlyList<ActingDelegationWindow>> ListAllAsync(CancellationToken ct = default);
    Task<ActingDelegationWindow?> FindAsync(long delegationId, CancellationToken ct = default);
    Task AddAsync(ActingDelegationWindow window, CancellationToken ct = default);
}

public sealed record AssignActingDelegationCommand(
    string PrincipalEmployeeId,
    string DelegateEmployeeId,
    string RoleName,
    string CostCenter,
    DateTime StartUtc,
    DateTime EndUtc,
    string? Reason) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.DelegationCreate;
}

public sealed class AssignActingDelegationHandler(
    IDelegationRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<AssignActingDelegationCommand, Result<long>>
{
    public async Task<Result<long>> Handle(AssignActingDelegationCommand request, CancellationToken ct)
    {
        var res = ActingDelegationWindow.Grant(
            request.PrincipalEmployeeId, request.DelegateEmployeeId, request.RoleName,
            request.CostCenter, request.StartUtc, request.EndUtc, request.Reason,
            currentUser.EmployeeId.Value);

        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }
}

public sealed record RevokeActingDelegationCommand(long DelegationId) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.DelegationDelete;
}

public sealed class RevokeActingDelegationHandler(
    IDelegationRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<RevokeActingDelegationCommand, Result>
{
    public async Task<Result> Handle(RevokeActingDelegationCommand request, CancellationToken ct)
    {
        var window = await repo.FindAsync(request.DelegationId, ct);
        if (window is null) return Result.Failure("Delegation window not found.");
        window.Revoke(currentUser.EmployeeId.Value);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
