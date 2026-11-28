using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities.Leave;

namespace Seyal.Data.Configurations;

public sealed class
    OrganizationLeaveEncashmentSnapshotConfiguration : IEntityTypeConfiguration<OrganizationLeaveEncashmentSnapshot>
{
    public void Configure(EntityTypeBuilder<OrganizationLeaveEncashmentSnapshot> builder)
    {
        builder.Property(s => s.State).HasConversion<string>();
        builder.HasIndex(s => new { s.OrganizationId, s.PaySlipId }).IsUnique();
        builder.HasIndex(s => new { s.OrganizationId, s.EmployeeId, s.ExitDate }).IsUnique()
               .HasFilter("\"State\" <> 'Released'");
        builder.HasOne(s => s.PaySlip).WithMany().HasForeignKey(s => s.PaySlipId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.Employee).WithMany().HasForeignKey(s => s.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(s => s.BenefitSchedule).WithMany().HasForeignKey(s => s.BenefitScheduleId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}