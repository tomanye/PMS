using BSC.Application.Abstractions;
using BSC.Application.Experience;
using BSC.Domain.ContinuousReview;
using BSC.Domain.Organization;
using BSC.Shared;
using FluentValidation;
using MediatR;
using BSC.Shared;
using FluentValidation;
using MediatR;
using Microsoft.Extensions.Logging;

namespace BSC.Application.Experience;

// ---------------------------------------------------------------------------
// Extended competency framework: proficiency level ladder, role profiles,
// and gap analysis against actual ratings.
// ---------------------------------------------------------------------------

public interface ICompetencyFrameworkRepository
{
    Task<CompetencyCatalogItem?> FindCompetencyAsync(long id, CancellationToken ct = default);
    Task<IReadOnlyList<CompetencyLevelDefinition>> ListLevelsAsync(long competencyId, CancellationToken ct = default);
    Task<CompetencyLevelDefinition?> FindLevelAsync(long id, CancellationToken ct = default);
    Task AddLevelAsync(CompetencyLevelDefinition level, CancellationToken ct = default);
    void RemoveLevel(CompetencyLevelDefinition level);

    Task<IReadOnlyList<RoleCompetencyProfile>> ListRoleProfileAsync(string roleName, CancellationToken ct = default);
    Task<IReadOnlyList<RoleCompetencyProfile>> ListAllRoleProfilesAsync(CancellationToken ct = default);
    Task<RoleCompetencyProfile?> FindRoleProfileAsync(long id, CancellationToken ct = default);
    Task AddRoleProfileAsync(RoleCompetencyProfile profile, CancellationToken ct = default);
    void RemoveRoleProfile(RoleCompetencyProfile profile);

    Task<IReadOnlyList<CompetencyRating>> ListRatingsAsync(IReadOnlyCollection<string> employeeIds, long reportingPeriodId, CancellationToken ct = default);
    Task<IReadOnlyList<Employee>> ListEmployeesInOrgUnitAsync(long orgUnitId, CancellationToken ct = default);
    Task<string?> FindEmployeeJobTitleAsync(string employeeId, CancellationToken ct = default);
}

public enum CompetencyGapBand
{
    MeetsRequirement = 1,
    ApproachingRequirement = 2,
    Gap = 3,
    CriticalGap = 4,
    ExceedsRequirement = 5,
    NotYetRated = 6
}

public sealed record CompetencyGapRowDto(
    long CompetencyId, string CompetencyCode, string CompetencyName, string Cluster,
    decimal RequiredLevel, decimal? ActualLevel, CompetencyGapBand Band, decimal? GapAmount,
    string? LatestRatingComments, string Recommendation);

public sealed record CompetencyGapReportDto(
    string SubjectLabel, long ReportingPeriodId, string? RoleName,
    IReadOnlyList<CompetencyGapRowDto> Rows, int CompetenciesRequired, int CompetenciesMeeting,
    int CompetenciesGapped, decimal ReadinessPercent, DateTimeOffset GeneratedAtUtc);

public sealed record TeamCompetencyGapRowDto(string EmployeeId, string FullName, string JobTitle,
    int GappedCompetencies, int CriticalGaps, decimal ReadinessPercent);

public sealed record GetCompetencyGapQuery(string? EmployeeId, string? RoleName, long ReportingPeriodId)
    : IQuery<CompetencyGapReportDto>, IRequirePermission { public string RequiredPermission => BscPermissions.CompetenciesRead; }

public sealed record GetTeamCompetencyGapsQuery(long OrgUnitId, long ReportingPeriodId)
    : IQuery<IReadOnlyList<TeamCompetencyGapRowDto>>, IRequirePermission { public string RequiredPermission => BscPermissions.CompetenciesRead; }

public sealed record DefineCompetencyLevelCommand(long CompetencyId, int LevelNumber, string LevelName, string Descriptor)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.CompetenciesManage; }

public sealed class DefineCompetencyLevelValidator : AbstractValidator<DefineCompetencyLevelCommand>
{
    public DefineCompetencyLevelValidator()
    {
        RuleFor(x => x.CompetencyId).GreaterThan(0);
        RuleFor(x => x.LevelNumber).InclusiveBetween(1, 5);
        RuleFor(x => x.LevelName).NotEmpty().MaximumLength(60);
        RuleFor(x => x.Descriptor).NotEmpty().MaximumLength(500);
    }
}

public sealed record RemoveCompetencyLevelCommand(long LevelId) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.CompetenciesManage; }

public sealed record SetRoleCompetencyRequirementCommand(string RoleName, long CompetencyId, decimal RequiredLevel, bool IsCritical)
    : ICommand<long>, IRequirePermission { public string RequiredPermission => BscPermissions.CompetenciesManage; }

public sealed class SetRoleCompetencyRequirementValidator : AbstractValidator<SetRoleCompetencyRequirementCommand>
{
    public SetRoleCompetencyRequirementValidator()
    {
        RuleFor(x => x.RoleName).NotEmpty().MaximumLength(80);
        RuleFor(x => x.CompetencyId).GreaterThan(0);
        RuleFor(x => x.RequiredLevel).InclusiveBetween(1m, 5m);
    }
}

public sealed record RemoveRoleCompetencyRequirementCommand(long ProfileId) : ICommand, IRequirePermission
{ public string RequiredPermission => BscPermissions.CompetenciesManage; }

public sealed record ListRoleCompetencyProfilesQuery(string? RoleName = null)
    : IQuery<IReadOnlyList<RoleCompetencyProfile>>, IRequirePermission { public string RequiredPermission => BscPermissions.CompetenciesRead; }

public sealed record ListCompetencyLevelsQuery(long CompetencyId)
    : IQuery<IReadOnlyList<CompetencyLevelDefinition>>, IRequirePermission { public string RequiredPermission => BscPermissions.CompetenciesRead; }

/// <summary>Deterministic gap banding: <0.5 approaching, <1.5 gap, >=1.5 critical; -0.5 exceeds.</summary>
public static class CompetencyGapAnalyzer
{
    public static CompetencyGapBand BandFor(decimal required, decimal? actual) => actual switch
    {
        null => CompetencyGapBand.NotYetRated,
        var a when a.Value >= required + 0.5m => CompetencyGapBand.ExceedsRequirement,
        var a when a.Value >= required - 0.25m => CompetencyGapBand.MeetsRequirement,
        var a when required - a.Value < 1m => CompetencyGapBand.ApproachingRequirement,
        var a when required - a.Value < 1.5m => CompetencyGapBand.Gap,
        _ => CompetencyGapBand.CriticalGap
    };

    public static string RecommendationFor(CompetencyGapBand band, string competencyName, decimal required) => band switch
    {
        CompetencyGapBand.NotYetRated => $"Schedule a rating conversation for '{competencyName}' (target level {required}).",
        CompetencyGapBand.ExceedsRequirement => $"'{competencyName}' exceeds the role requirement — consider stretch assignments or mentoring duties.",
        CompetencyGapBand.MeetsRequirement => $"'{competencyName}' meets the role requirement (level {required}).",
        CompetencyGapBand.ApproachingRequirement => $"Close the small gap in '{competencyName}' with targeted coaching before the next review.",
        CompetencyGapBand.Gap => $"Create or update an IDP for '{competencyName}': training + on-the-job practice (target level {required}).",
        _ => $"Critical gap in '{competencyName}': prioritize in the next IDP cycle with formal training and mentorship (target level {required})."
    };

    public static decimal ReadinessPercent(IReadOnlyList<CompetencyGapRowDto> rows)
    {
        if (rows.Count == 0) return 0m;
        var scored = rows.Sum(r => r.Band switch
        {
            CompetencyGapBand.ExceedsRequirement => 1.0m,
            CompetencyGapBand.MeetsRequirement => 1.0m,
            CompetencyGapBand.ApproachingRequirement => 0.6m,
            CompetencyGapBand.Gap => 0.3m,
            CompetencyGapBand.CriticalGap => 0.0m,
            _ => 0.0m // not yet rated counts as not ready
        });
        return decimal.Round(scored * 100m / rows.Count, 1);
    }
}

public sealed class CompetencyFrameworkCommandHandlers(
    ICompetencyFrameworkRepository repo, IUnitOfWork uow, ICurrentUserContext currentUser)
    : IRequestHandler<DefineCompetencyLevelCommand, Result<long>>,
      IRequestHandler<RemoveCompetencyLevelCommand, Result>,
      IRequestHandler<SetRoleCompetencyRequirementCommand, Result<long>>,
      IRequestHandler<RemoveRoleCompetencyRequirementCommand, Result>,
      IRequestHandler<ListCompetencyLevelsQuery, IReadOnlyList<CompetencyLevelDefinition>>,
      IRequestHandler<ListRoleCompetencyProfilesQuery, IReadOnlyList<RoleCompetencyProfile>>
{
    private string Actor => currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : "SYSTEM";

    public async Task<Result<long>> Handle(DefineCompetencyLevelCommand request, CancellationToken ct)
    {
        if (await repo.FindCompetencyAsync(request.CompetencyId, ct) is null)
            return Result<long>.Failure("Competency not found in the catalog.");
        if ((await repo.ListLevelsAsync(request.CompetencyId, ct)).Any(l => l.LevelNumber == request.LevelNumber))
            return Result<long>.Failure($"Level {request.LevelNumber} is already defined for this competency.");

        var res = CompetencyLevelDefinition.Create(request.CompetencyId, request.LevelNumber, request.LevelName, request.Descriptor, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddLevelAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result> Handle(RemoveCompetencyLevelCommand request, CancellationToken ct)
    {
        var level = await repo.FindLevelAsync(request.LevelId, ct);
        if (level is null) return Result.Failure("Competency level not found.");
        repo.RemoveLevel(level);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public async Task<Result<long>> Handle(SetRoleCompetencyRequirementCommand request, CancellationToken ct)
    {
        if (await repo.FindCompetencyAsync(request.CompetencyId, ct) is null)
            return Result<long>.Failure("Competency not found in the catalog.");
        var existing = (await repo.ListRoleProfileAsync(request.RoleName.Trim(), ct))
            .FirstOrDefault(p => p.CompetencyCatalogItemId == request.CompetencyId);
        if (existing is not null)
        {
            existing.UpdateRequirement(request.RequiredLevel, request.IsCritical, Actor);
            await uow.SaveChangesAsync(ct);
            return Result<long>.Success(existing.Id);
        }

        var res = RoleCompetencyProfile.Create(request.RoleName, request.CompetencyId, request.RequiredLevel, request.IsCritical, Actor);
        if (res.IsFailure) return Result<long>.Failure(res.Error!);
        await repo.AddRoleProfileAsync(res.Value!, ct);
        await uow.SaveChangesAsync(ct);
        return Result<long>.Success(res.Value!.Id);
    }

    public async Task<Result> Handle(RemoveRoleCompetencyRequirementCommand request, CancellationToken ct)
    {
        var profile = await repo.FindRoleProfileAsync(request.ProfileId, ct);
        if (profile is null) return Result.Failure("Role competency requirement not found.");
        repo.RemoveRoleProfile(profile);
        await uow.SaveChangesAsync(ct);
        return Result.Success();
    }

    public Task<IReadOnlyList<CompetencyLevelDefinition>> Handle(ListCompetencyLevelsQuery request, CancellationToken ct) =>
        repo.ListLevelsAsync(request.CompetencyId, ct);

    public Task<IReadOnlyList<RoleCompetencyProfile>> Handle(ListRoleCompetencyProfilesQuery request, CancellationToken ct) =>
        request.RoleName is null ? repo.ListAllRoleProfilesAsync(ct) : repo.ListRoleProfileAsync(request.RoleName.Trim(), ct);
}

public sealed class CompetencyFrameworkQueryHandlers(
    ICompetencyFrameworkRepository repo,
    ICompetencyFrameworkRepository frameworkRepo,
    IEmployeeExperienceRepository experienceRepo,
    ICurrentUserContext currentUser,
    ILogger<CompetencyFrameworkQueryHandlers> logger)
    : IRequestHandler<GetCompetencyGapQuery, CompetencyGapReportDto>,
      IRequestHandler<GetTeamCompetencyGapsQuery, IReadOnlyList<TeamCompetencyGapRowDto>>
{
    public async Task<CompetencyGapReportDto> Handle(GetCompetencyGapQuery request, CancellationToken ct)
    {
        var employeeId = request.EmployeeId ?? (currentUser.IsAuthenticated ? currentUser.EmployeeId.Value : null);
        if (employeeId is null) throw new InvalidOperationException("An employee id is required.");

        var jobTitle = await repo.FindEmployeeJobTitleAsync(employeeId, ct) ?? "Staff";
        var roleName = request.RoleName ?? MapJobTitleToRole(jobTitle);
        var profile = await repo.ListRoleProfileAsync(roleName, ct);
        if (profile.Count == 0)
            return new CompetencyGapReportDto($"{employeeId} ({jobTitle})", request.ReportingPeriodId, roleName, [], 0, 0, 0, 0m, DateTimeOffset.UtcNow);

        var ratings = await repo.ListRatingsAsync([employeeId], request.ReportingPeriodId, ct);
        var ratingsByCompetency = ratings.GroupBy(r => r.CompetencyCatalogItemId)
            .ToDictionary(g => g.Key, g => decimal.Round(g.Average(r => r.RatingOutOf5), 2));

        var rows = new List<CompetencyGapRowDto>();
        foreach (var requirement in profile)
        {
            var competency = await frameworkRepo.FindCompetencyAsync(requirement.CompetencyCatalogItemId, ct);
            if (competency is null) continue;
            var actual = ratingsByCompetency.TryGetValue(requirement.CompetencyCatalogItemId, out var a) ? a : (decimal?)null;
            var band = CompetencyGapAnalyzer.BandFor(requirement.RequiredLevel, actual);
            var latest = ratings.Where(r => r.CompetencyCatalogItemId == requirement.CompetencyCatalogItemId)
                .OrderByDescending(r => r.RatedAtUtc).FirstOrDefault()?.Comments;
            rows.Add(new CompetencyGapRowDto(competency.Id, competency.Code, competency.Name, competency.Cluster,
                requirement.RequiredLevel, actual, band,
                GapAmount: actual is null ? (decimal?)null : decimal.Round(actual.Value - requirement.RequiredLevel, 2),
                latest, CompetencyGapAnalyzer.RecommendationFor(band, competency.Name, requirement.RequiredLevel)));
        }

        return new CompetencyGapReportDto(
            $"{employeeId} ({jobTitle})", request.ReportingPeriodId, roleName, rows,
            rows.Count,
            rows.Count(r => r.Band is CompetencyGapBand.MeetsRequirement or CompetencyGapBand.ExceedsRequirement),
            rows.Count(r => r.Band is CompetencyGapBand.Gap or CompetencyGapBand.CriticalGap),
            CompetencyGapAnalyzer.ReadinessPercent(rows), DateTimeOffset.UtcNow);
    }

    public async Task<IReadOnlyList<TeamCompetencyGapRowDto>> Handle(GetTeamCompetencyGapsQuery request, CancellationToken ct)
    {
        var employees = await repo.ListEmployeesInOrgUnitAsync(request.OrgUnitId, ct);
        var roleProfiles = await repo.ListAllRoleProfilesAsync(ct);
        if (roleProfiles.Count == 0 || employees.Count == 0) return [];

        var employeeIds = employees.Select(e => e.EmployeeId).ToList();
        var ratings = await repo.ListRatingsAsync(employeeIds, request.ReportingPeriodId, ct);
        var ratingsByEmployee = ratings.GroupBy(r => r.EmployeeId)
            .ToDictionary(g => g.Key, g => g.GroupBy(r => r.CompetencyCatalogItemId)
                .ToDictionary(g2 => g2.Key, g2 => decimal.Round(g2.Average(r => r.RatingOutOf5), 2)));

        var result = new List<TeamCompetencyGapRowDto>();
        foreach (var employee in employees)
        {
            var jobTitle = employee.JobTitle;
            var roleName = MapJobTitleToRole(jobTitle);
            var profile = roleProfiles.Where(p => p.RoleName.Equals(roleName, StringComparison.OrdinalIgnoreCase)).ToList();
            if (profile.Count == 0) continue;
            var employeeRatings = ratingsByEmployee.TryGetValue(employee.EmployeeId, out var r) ? r : new Dictionary<long, decimal>();

            int gapped = 0, critical = 0;
            foreach (var requirement in profile)
            {
                var band = CompetencyGapAnalyzer.BandFor(requirement.RequiredLevel,
                    employeeRatings.TryGetValue(requirement.CompetencyCatalogItemId, out var actual) ? actual : null);
                if (band is CompetencyGapBand.Gap or CompetencyGapBand.CriticalGap) gapped++;
                if (band is CompetencyGapBand.CriticalGap) critical++;
            }
            if (gapped == 0) continue;
            result.Add(new TeamCompetencyGapRowDto(employee.EmployeeId, employee.FullName, jobTitle, gapped, critical,
                decimal.Round(100m - gapped * 100m / Math.Max(1, profile.Count), 1)));
        }

        return result.OrderByDescending(r => r.CriticalGaps).ThenByDescending(r => r.GappedCompetencies).ToList();
    }

    /// <summary>Position → role mapping used when no explicit role is supplied.</summary>
    private static string MapJobTitleToRole(string jobTitle)
    {
        var t = jobTitle.ToLowerInvariant();
        if (t.Contains("director") || t.Contains("ዳይሬክተር")) return PmsRoles.Director;
        if (t.Contains("branch manager") || t.Contains("ቅጥር አስተዳዳሪ") || t.Contains("manager")) return PmsRoles.BranchManager;
        if (t.Contains("team") || t.Contains("lead") || t.Contains("ግሪፕ")) return PmsRoles.TeamLeader;
        if (t.Contains("vp") || t.Contains("deputy") || t.Contains("vice")) return PmsRoles.CorporateVp;
        if (t.Contains("hr")) return PmsRoles.CorporateHr;
        return PmsRoles.NonManagementEmployee;
    }
}
