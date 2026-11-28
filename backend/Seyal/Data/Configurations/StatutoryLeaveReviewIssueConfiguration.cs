using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities.Leave;

namespace Seyal.Data.Configurations;

public sealed class StatutoryLeaveReviewIssueConfiguration : IEntityTypeConfiguration<StatutoryLeaveReviewIssue>
{
    public void Configure(EntityTypeBuilder<StatutoryLeaveReviewIssue> builder)
    {
        builder.HasIndex(i => new { i.OrganizationId, i.EmployeeId, i.AssessmentYear, i.Regime })
               .IsUnique().AreNullsDistinct(false);
        builder.Property(i => i.Regime).HasConversion<string>();
        builder.Property(i => i.Reason).HasMaxLength(500);
        builder.HasOne(i => i.Branch).WithMany().HasForeignKey(i => i.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Employee).WithMany().HasForeignKey(i => i.EmployeeId).OnDelete(DeleteBehavior.Restrict);
    }
}