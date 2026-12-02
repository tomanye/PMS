using BSC.Domain.Scorecard;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BSC.Infrastructure.Persistence.Configurations;

public sealed class PerspectiveWeightConfigConfiguration : IEntityTypeConfiguration<PerspectiveWeightConfig>
{
    public void Configure(EntityTypeBuilder<PerspectiveWeightConfig> e)
    {
        e.ToTable("PerspectiveWeights", "bsc");
        e.HasIndex(x => new { x.StrategyMapId, x.OrgUnitId, x.Perspective }).IsUnique();
        e.Property(x => x.AmharicName).HasMaxLength(200).IsRequired();
        e.Property(x => x.EnglishName).HasMaxLength(120).IsRequired();
        e.Property(x => x.WeightPercent).HasPrecision(6, 2);
        e.Property(x => x.MinGovernanceWeightPercent).HasPrecision(6, 2);
        e.Property(x => x.MaxGovernanceWeightPercent).HasPrecision(6, 2);
        e.Property(x => x.RowVersion).IsRowVersion();
    }
}

public sealed class PlanningCycleConfiguration : IEntityTypeConfiguration<PlanningCycle>
{
    public void Configure(EntityTypeBuilder<PlanningCycle> e)
    {
        e.ToTable("PlanningCycles", "cfg");
        e.HasIndex(x => x.CycleCode).IsUnique();
        e.Property(x => x.CycleCode).HasMaxLength(32).IsRequired();
        e.Property(x => x.TitleAm).HasMaxLength(250).IsRequired();
        e.Property(x => x.TitleEn).HasMaxLength(250).IsRequired();
        e.Property(x => x.EthiopianYearLabel).HasMaxLength(64).IsRequired();
        e.Property(x => x.RowVersion).IsRowVersion();
        e.HasMany(x => x.VersionSnapshots).WithOne().HasForeignKey(v => v.PlanningCycleId).OnDelete(DeleteBehavior.Cascade);
        e.Navigation(x => x.VersionSnapshots).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class PlanVersionSnapshotConfiguration : IEntityTypeConfiguration<PlanVersionSnapshot>
{
    public void Configure(EntityTypeBuilder<PlanVersionSnapshot> e)
    {
        e.ToTable("PlanVersionSnapshots", "bsc");
        e.Property(x => x.ChangeSummary).HasMaxLength(300);
    }
}

public sealed class KpiQuarterlyTargetConfiguration : IEntityTypeConfiguration<KpiQuarterlyTarget>
{
    public void Configure(EntityTypeBuilder<KpiQuarterlyTarget> e)
    {
        e.ToTable("KpiQuarterlyTargets", "kpi");
        e.HasIndex(x => new { x.KpiDefinitionId, x.PlanYearLabel }).IsUnique();
        e.Property(x => x.PlanYearLabel).HasMaxLength(32).IsRequired();
        e.Property(x => x.ResponsibleOwnerName).HasMaxLength(150);
        e.Property(x => x.BaselineValue).HasPrecision(18, 4);
        e.Property(x => x.Q1Target).HasPrecision(18, 4);
        e.Property(x => x.Q2Target).HasPrecision(18, 4);
        e.Property(x => x.Q3Target).HasPrecision(18, 4);
        e.Property(x => x.Q4Target).HasPrecision(18, 4);
        e.Property(x => x.HalfYearCumulativeTarget).HasPrecision(18, 4);
        e.Property(x => x.AnnualTarget).HasPrecision(18, 4);
        e.Property(x => x.Q1Actual).HasPrecision(18, 4);
        e.Property(x => x.Q2Actual).HasPrecision(18, 4);
        e.Property(x => x.Q3Actual).HasPrecision(18, 4);
        e.Property(x => x.Q4Actual).HasPrecision(18, 4);
        e.Property(x => x.Q1Numerator).HasPrecision(18, 4);
        e.Property(x => x.Q1Denominator).HasPrecision(18, 4);
        e.Property(x => x.Q2Numerator).HasPrecision(18, 4);
        e.Property(x => x.Q2Denominator).HasPrecision(18, 4);
        e.Property(x => x.Q3Numerator).HasPrecision(18, 4);
        e.Property(x => x.Q3Denominator).HasPrecision(18, 4);
        e.Property(x => x.Q4Numerator).HasPrecision(18, 4);
        e.Property(x => x.Q4Denominator).HasPrecision(18, 4);
        e.Property(x => x.RowVersion).IsRowVersion();
    }
}

public sealed class KpiDefinitionVersionConfiguration : IEntityTypeConfiguration<KpiDefinitionVersion>
{
    public void Configure(EntityTypeBuilder<KpiDefinitionVersion> e)
    {
        e.ToTable("KpiDefinitionVersions", "kpi");
        e.HasIndex(x => new { x.KpiDefinitionId, x.VersionNumber });
        e.Property(x => x.WeightPercent).HasPrecision(6, 2);
        e.Property(x => x.AnnualTargetValue).HasPrecision(18, 4);
        e.Property(x => x.FormulaExpression).HasMaxLength(300);
        e.Property(x => x.ChangeReason).HasMaxLength(300);
    }
}

public sealed class PlanImportBatchConfiguration : IEntityTypeConfiguration<PlanImportBatch>
{
    public void Configure(EntityTypeBuilder<PlanImportBatch> e)
    {
        e.ToTable("PlanImportBatches", "bsc");
        e.Property(x => x.FileName).HasMaxLength(260).IsRequired();
        e.Property(x => x.SheetName).HasMaxLength(120).IsRequired();
        e.Property(x => x.ImportedBy).HasMaxLength(32).IsRequired();
        e.Property(x => x.RowVersion).IsRowVersion();
        e.HasMany(x => x.Rows).WithOne().HasForeignKey(r => r.PlanImportBatchId).OnDelete(DeleteBehavior.Cascade);
        e.Navigation(x => x.Rows).UsePropertyAccessMode(PropertyAccessMode.Field);
    }
}

public sealed class PlanImportRowLogConfiguration : IEntityTypeConfiguration<PlanImportRowLog>
{
    public void Configure(EntityTypeBuilder<PlanImportRowLog> e)
    {
        e.ToTable("PlanImportRowLogs", "bsc");
        e.Property(x => x.PerspectiveLabel).HasMaxLength(200);
        e.Property(x => x.ObjectiveTitle).HasMaxLength(400);
        e.Property(x => x.KpiTitle).HasMaxLength(400);
        e.Property(x => x.ResponsibleOwner).HasMaxLength(150);
        e.Property(x => x.ImportStatus).HasMaxLength(32);
        e.Property(x => x.Notes).HasMaxLength(500);
    }
}
