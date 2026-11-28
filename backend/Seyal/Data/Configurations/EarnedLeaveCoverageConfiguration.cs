using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities.Leave;

namespace Seyal.Data.Configurations;

public sealed class EarnedLeaveCoverageConfiguration : IEntityTypeConfiguration<EarnedLeaveCoverage>
{
    public void Configure(EntityTypeBuilder<EarnedLeaveCoverage> builder)
    {
        builder.Property(c => c.Regime).HasConversion<string>();
        builder.Property(c => c.AppropriateGovernment).HasConversion<string>();
        builder.Property(c => c.OshWorkerCategory).HasConversion<string>();
        builder.Property(c => c.ApprovedOshRounding).HasConversion<string>();
        builder.Property(c => c.CombinedTreatment).HasConversion<string>();
        builder.Property(c => c.ApprovalReference).HasMaxLength(200);
        builder.HasIndex(c => new { c.OrganizationId, c.BranchId, c.EmployeeId, c.DesignationId, c.EffectiveFrom })
               .IsUnique()
               .AreNullsDistinct(false);
        builder.HasOne(c => c.Employee).WithMany().HasForeignKey(c => c.EmployeeId)
               .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Designation).WithMany().HasForeignKey(c => c.DesignationId)
               .OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint(
            "CK_EarnedLeaveCoverage_Selector",
            "\"EmployeeId\" IS NULL OR \"DesignationId\" IS NULL"));
    }
}