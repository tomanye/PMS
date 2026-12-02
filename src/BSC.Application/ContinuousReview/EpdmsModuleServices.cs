using BSC.Application.Abstractions;
using BSC.Domain.ContinuousReview;
using BSC.Shared;
using FluentValidation;
using MediatR;

namespace BSC.Application.ContinuousReview;

public interface IEpdmsRepository
{
    Task<IReadOnlyList<EpdmsRecord>> ListByEmployeeAsync(string? employeeId, CancellationToken ct = default);
    Task<EpdmsRecord?> FindByIdAsync(long id, CancellationToken ct = default);
    Task AddAsync(EpdmsRecord record, CancellationToken ct = default);
}

public sealed record RecordMonthlyEpdmsCommand(
    string EmployeeId,
    long OrgUnitId,
    string CostCenter,
    EpdmsCadence Cadence,
    int CalendarYear,
    int CalendarMonth,
    string DeliverableTitle,
    decimal PlannedValue,
    decimal ActualValue,
    string CoachingNotes) : ICommand<long>, IRequirePermission
{
    public string RequiredPermission => BscPermissions.EpdmsCreate;
}

public sealed class RecordMonthlyEpdmsValidator : AbstractValidator<RecordMonthlyEpdmsCommand>
{
    public RecordMonthlyEpdmsValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.CalendarMonth).InclusiveBetween(1, 12);
        RuleFor(x => x.DeliverableTitle).NotEmpty().MaximumLength(250);
    }
}

public sealed class RecordMonthlyEpdmsHandler(
    IEpdmsRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<RecordMonthlyEpdmsCommand, Result<long>>
{
    public async Task<Result<long>> Handle(RecordMonthlyEpdmsCommand request, CancellationToken ct)
    {
        var created = EpdmsRecord.Create(
            request.EmployeeId, request.OrgUnitId, request.CostCenter,
            request.Cadence, request.CalendarYear, request.CalendarMonth,
            request.DeliverableTitle, request.PlannedValue, request.ActualValue,
            request.CoachingNotes, currentUser.EmployeeId.Value);

        if (created.IsFailure) return Result<long>.Failure(created.Error!);
        await repo.AddAsync(created.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(created.Value!.Id);
    }
}

public sealed record SignEpdmsByEmployeeCommand(long RecordId) : ICommand, IRequirePermission
{
    public string RequiredPermission => BscPermissions.EpdmsUpdate;
}

public sealed class SignEpdmsByEmployeeHandler(
    IEpdmsRepository repo,
    IUnitOfWork uow,
    ICurrentUserContext currentUser) : IRequestHandler<SignEpdmsByEmployeeCommand, Result>
{
    public async Task<Result> Handle(SignEpdmsByEmployeeCommand request, CancellationToken ct)
    {
        var record = await repo.FindByIdAsync(request.RecordId, ct);
        if (record is null) return Result.Failure($"EPDMS record #{request.RecordId} not found.");

        var res = record.SignByEmployee(currentUser.EmployeeId.Value);
        if (res.IsFailure) return res;

        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }
}
