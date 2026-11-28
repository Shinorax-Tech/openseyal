using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities;

namespace Seyal.Data.Configurations;

public class WfhPolicyConfiguration : IEntityTypeConfiguration<WfhPolicy>
{
    public void Configure(EntityTypeBuilder<WfhPolicy> builder)
    {
        builder.Property(p => p.Period).HasConversion<string>();
        builder.Property(p => p.ResetMonth).HasDefaultValue(1);
        builder.ToTable(t => t.HasCheckConstraint("CK_WfhPolicies_ResetMonth", "\"ResetMonth\" BETWEEN 1 AND 12"));
        builder.HasOne(p => p.Branch).WithMany().HasForeignKey(p => p.BranchId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(p => new { p.OrganizationId, p.BranchId }).IsUnique().AreNullsDistinct(false)
               .HasFilter("\"DeletedAt\" IS NULL");
    }
}

public class WfhBalanceConfiguration : IEntityTypeConfiguration<WfhBalance>
{
    public void Configure(EntityTypeBuilder<WfhBalance> builder)
    {
        builder.Property(b => b.Period).HasConversion<string>();
        builder.Ignore(b => b.AvailableDays);
        builder.HasOne(b => b.Employee).WithMany().HasForeignKey(b => b.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(b => new { b.OrganizationId, b.EmployeeId, b.PeriodStart, b.PeriodEnd }).IsUnique()
               .HasFilter("\"DeletedAt\" IS NULL");
    }
}

public class WfhRequestConfiguration : IEntityTypeConfiguration<WfhRequest>
{
    public void Configure(EntityTypeBuilder<WfhRequest> builder)
    {
        builder.Property(r => r.Status).HasConversion<string>();
        builder.Property(r => r.Reason).HasMaxLength(1024);
        builder.Property(r => r.RejectedReason).HasMaxLength(2000);
        builder.HasOne(r => r.Employee).WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(r => new { r.OrganizationId, r.EmployeeId, r.StartDate, r.EndDate });
        builder.HasIndex(r => new { r.OrganizationId, r.Status });
    }
}

public class WfhRequestAllocationConfiguration : IEntityTypeConfiguration<WfhRequestAllocation>
{
    public void Configure(EntityTypeBuilder<WfhRequestAllocation> builder)
    {
        builder.HasOne(a => a.Request).WithMany(r => r.Allocations).HasForeignKey(a => a.WfhRequestId)
               .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Balance).WithMany().HasForeignKey(a => a.WfhBalanceId)
               .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(a => new { a.OrganizationId, a.WfhRequestId, a.WfhBalanceId }).IsUnique();
    }
}