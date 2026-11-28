using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities.Leave;

namespace Seyal.Data.Configurations;

public sealed class StatutoryLeaveCashoutConfiguration : IEntityTypeConfiguration<StatutoryLeaveCashout>
{
    public void Configure(EntityTypeBuilder<StatutoryLeaveCashout> builder)
    {
        builder.Property(c => c.Kind).HasConversion<string>();
        builder.Property(c => c.State).HasConversion<string>();
        builder.Property(c => c.SourceRegime).HasConversion<string>();
        builder.Property(c => c.WageEvidence).HasMaxLength(500);
        builder.Property(c => c.ReviewReference).HasMaxLength(200);
        builder.HasIndex(c => new { c.OrganizationId, c.EmployeeId, c.AsOf, c.Kind, c.SourceRegime }).IsUnique()
               .AreNullsDistinct(false)
               .HasFilter("\"Kind\" = 'Separation' AND \"State\" <> 'Released'");
        builder.HasOne(c => c.PaySlip).WithMany().HasForeignKey(c => c.PaySlipId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Employee).WithMany().HasForeignKey(c => c.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Branch).WithMany().HasForeignKey(c => c.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.Coverage).WithMany().HasForeignKey(c => c.CoverageId).OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class
    StatutoryLeaveCashoutAllocationConfiguration : IEntityTypeConfiguration<StatutoryLeaveCashoutAllocation>
{
    public void Configure(EntityTypeBuilder<StatutoryLeaveCashoutAllocation> builder)
    {
        builder.HasIndex(a => new { a.OrganizationId, a.CashoutId, a.LotId }).IsUnique();
        builder.HasOne(a => a.Cashout).WithMany(c => c.Allocations).HasForeignKey(a => a.CashoutId)
               .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Lot).WithMany().HasForeignKey(a => a.LotId).OnDelete(DeleteBehavior.Restrict);
    }
}