using BSC.Domain.Common;
using BSC.Shared;

namespace BSC.Domain.ContinuousReview;


public sealed class CompetencyLevelDefinition : BSC.Domain.Common.Entity<long>
{
    private CompetencyLevelDefinition() { }

    public long CompetencyCatalogItemId { get; private set; }
    /// <summary>1..5 anchored to the 1-5 rating scale.</summary>
    public int LevelNumber { get; private set; }
    public string LevelName { get; private set; } = string.Empty;
    public string Descriptor { get; private set; } = string.Empty;

    public static Result<CompetencyLevelDefinition> Create(
        long competencyId, int levelNumber, string levelName, string descriptor, string actorId)
    {
        if (competencyId <= 0) return Result<CompetencyLevelDefinition>.Failure("A catalog competency is required.");
        if (levelNumber is < 1 or > 5) return Result<CompetencyLevelDefinition>.Failure("Level number must be 1-5.");
        if (string.IsNullOrWhiteSpace(levelName) || string.IsNullOrWhiteSpace(descriptor))
            return Result<CompetencyLevelDefinition>.Failure("Level name and descriptor are required.");

        return Result<CompetencyLevelDefinition>.Success(new CompetencyLevelDefinition
        {
            CompetencyCatalogItemId = competencyId,
            LevelNumber = levelNumber,
            LevelName = levelName.Trim(),
            Descriptor = descriptor.Trim(),
            CreatedBy = actorId
        });
    }
}

public sealed class RoleCompetencyProfile : BSC.Domain.Common.Entity<long>
{
    private RoleCompetencyProfile() { }

    public string RoleName { get; private set; } = string.Empty;
    public long CompetencyCatalogItemId { get; private set; }
    /// <summary>Minimum level (1-5) required to hold the role.</summary>
    public decimal RequiredLevel { get; private set; }
    /// <summary>Critical requirements block promotion/confirmation workflows.</summary>
    public bool IsCritical { get; private set; }

    public static Result<RoleCompetencyProfile> Create(
        string roleName, long competencyCatalogItemId, decimal requiredLevel, bool isCritical, string actorId)
    {
        if (string.IsNullOrWhiteSpace(roleName) || roleName.Trim().Length > 80)
            return Result<RoleCompetencyProfile>.Failure("A role name of at most 80 characters is required.");
        if (competencyCatalogItemId <= 0) return Result<RoleCompetencyProfile>.Failure("A catalog competency is required.");
        if (requiredLevel is < 1m or > 5m) return Result<RoleCompetencyProfile>.Failure("Required level must be between 1 and 5.");

        return Result<RoleCompetencyProfile>.Success(new RoleCompetencyProfile
        {
            RoleName = roleName.Trim(),
            CompetencyCatalogItemId = competencyCatalogItemId,
            RequiredLevel = requiredLevel,
            IsCritical = isCritical,
            CreatedBy = actorId
        });
    }

    public void UpdateRequirement(decimal requiredLevel, bool isCritical, string actorId)
    {
        if (requiredLevel is < 1m or > 5m) return;
        RequiredLevel = requiredLevel;
        IsCritical = isCritical;
        TouchRevision(actorId);
    }
}
