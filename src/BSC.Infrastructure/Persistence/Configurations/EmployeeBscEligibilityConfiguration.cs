using BSC.Domain.Evaluation;
using BSC.Domain.Organization;
using BSC.Domain.Scorecard;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace BSC.Infrastructure.Persistence.Configurations;

public sealed class EmployeeBscEligibilityConfiguration : IEntityTypeConfiguration<EmployeeBscEligibility>
{
    public void Configure(EntityTypeBuilder<EmployeeBscEligibility> builder)
    {
        builder.ToTable("EmployeeBscEligibilities", "evl", table =>
        {
            table.HasCheckConstraint("CK_EmployeeBscEligibilities_Dates", "EffectiveTo >= EffectiveFrom");
            table.HasCheckConstraint("CK_EmployeeBscEligibilities_ActiveDays", "ActiveDaysInPeriod >= 0 AND TotalPeriodDays >= 1 AND ActiveDaysInPeriod <= TotalPeriodDays");
        });

        builder.HasKey(x => x.Id);

        builder.Property(x => x.EmployeeId)
            .HasMaxLength(8)
            .IsRequired();

        builder.Property(x => x.CostCenter)
            .HasMaxLength(32)
            .IsRequired();

        builder.Property(x => x.ProratedWeightFactor)
            .HasPrecision(5, 4);

        builder.Property(x => x.Justification)
            .HasMaxLength(1000);

        builder.Property(x => x.ApprovedByUserId)
            .HasMaxLength(8);

        builder.Property(x => x.CreatedBy)
            .HasMaxLength(8);

        builder.Property(x => x.RevisedBy)
            .HasMaxLength(8);

        builder.Property(x => x.RowVersion)
            .IsRowVersion();

        builder.Ignore(x => x.IsScoreLocked);

        builder.HasIndex(x => new { x.EvaluationPeriodId, x.EmployeeId })
            .HasDatabaseName("IX_EmployeeBscEligibilities_Period_Employee")
            .IsUnique();

        builder.HasIndex(x => x.EligibilityStatus)
            .HasDatabaseName("IX_EmployeeBscEligibilities_EligibilityStatus");

        builder.HasIndex(x => new { x.EvaluationPeriodId, x.OrgUnitId, x.EligibilityStatus })
            .HasDatabaseName("IX_EmployeeBscEligibilities_Period_OrgUnit_Status");

        builder.HasOne<ReportingPeriod>()
            .WithMany()
            .HasForeignKey(x => x.EvaluationPeriodId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<OrgUnit>()
            .WithMany()
            .HasForeignKey(x => x.OrgUnitId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<Employee>()
            .WithMany()
            .HasForeignKey(x => x.EmployeeId)
            .HasPrincipalKey(e => e.EmployeeId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
