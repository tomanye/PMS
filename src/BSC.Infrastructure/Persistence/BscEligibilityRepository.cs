using BSC.Application.Eligibility;
using BSC.Domain.Evaluation;
using BSC.Shared;
using Microsoft.EntityFrameworkCore;

namespace BSC.Infrastructure.Persistence;

public sealed class BscEligibilityRepository(BscDbContext db) : IBscEligibilityRepository
{
    public Task<EmployeeBscEligibility?> FindAsync(long id, CancellationToken ct = default) =>
        db.EmployeeBscEligibilities.FirstOrDefaultAsync(x => x.Id == id, ct);

    public Task<EmployeeBscEligibility?> FindByEmployeeAndPeriodAsync(
        string employeeId,
        long evaluationPeriodId,
        CancellationToken ct = default) =>
        db.EmployeeBscEligibilities.FirstOrDefaultAsync(
            x => x.EmployeeId == employeeId && x.EvaluationPeriodId == evaluationPeriodId && x.Status == RecordStatus.Active,
            ct);

    public async Task<IReadOnlyList<EmployeeBscEligibility>> ListByPeriodAsync(
        long evaluationPeriodId,
        long? orgUnitId = null,
        BscEligibilityStatus? status = null,
        BscExclusionReason? reason = null,
        CancellationToken ct = default)
    {
        var query = db.EmployeeBscEligibilities.AsNoTracking()
            .Where(x => x.EvaluationPeriodId == evaluationPeriodId && x.Status == RecordStatus.Active);

        if (orgUnitId.HasValue)
            query = query.Where(x => x.OrgUnitId == orgUnitId.Value);

        if (status.HasValue)
            query = query.Where(x => x.EligibilityStatus == status.Value);

        if (reason.HasValue)
            query = query.Where(x => x.ExclusionReason == reason.Value);

        return await query
            .OrderBy(x => x.OrgUnitId)
            .ThenBy(x => x.EmployeeId)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<EmployeeBscEligibility>> ListAllActiveAsync(CancellationToken ct = default) =>
        await db.EmployeeBscEligibilities.AsNoTracking()
            .Where(x => x.Status == RecordStatus.Active)
            .ToListAsync(ct);

    public async Task<HashSet<string>> GetNonEligibleEmployeeIdsAsync(long evaluationPeriodId, CancellationToken ct = default)
    {
        var ids = await db.EmployeeBscEligibilities.AsNoTracking()
            .Where(x => x.EvaluationPeriodId == evaluationPeriodId &&
                        x.Status == RecordStatus.Active &&
                        x.EligibilityStatus == BscEligibilityStatus.NonEligible)
            .Select(x => x.EmployeeId)
            .ToListAsync(ct);

        return ids.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public async Task AddAsync(EmployeeBscEligibility eligibility, CancellationToken ct = default) =>
        await db.EmployeeBscEligibilities.AddAsync(eligibility, ct);

    public async Task AddRangeAsync(IEnumerable<EmployeeBscEligibility> eligibilities, CancellationToken ct = default) =>
        await db.EmployeeBscEligibilities.AddRangeAsync(eligibilities, ct);
}
