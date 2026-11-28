using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities;

namespace Seyal.Data.Configurations;

public class EmployeeAssignmentConfiguration : IEntityTypeConfiguration<EmployeeAssignment>
{
    public void Configure(EntityTypeBuilder<EmployeeAssignment> b)
    {
        b.HasIndex(a => new { a.OrganizationId, a.EmployeeId, a.EffectiveFrom });
        b.HasIndex(a => new { a.OrganizationId, a.BranchId, a.EffectiveFrom });
        b.HasOne(a => a.Employee).WithMany(e => e.Assignments)
         .HasForeignKey(a => new { a.EmployeeId, a.OrganizationId })
         .HasPrincipalKey(e => new { e.Id, e.OrganizationId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(a => a.Branch).WithMany(br => br.Assignments)
         .HasForeignKey(a => new { a.BranchId, a.OrganizationId })
         .HasPrincipalKey(x => new { x.Id, x.OrganizationId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(a => a.Department).WithMany(x => x.Assignments).HasForeignKey(a => a.DepartmentId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(a => a.Designation).WithMany(x => x.Assignments).HasForeignKey(a => a.DesignationId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(a => a.Shift).WithMany(x => x.Assignments).HasForeignKey(a => a.ShiftId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(a => a.WorkWeekProfile).WithMany(x => x.Assignments).HasForeignKey(a => a.WorkWeekProfileId)
         .OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint(
            "CK_Assignment_Dates",
            "\"EffectiveTo\" IS NULL OR \"EffectiveTo\" > \"EffectiveFrom\""));
    }
}

public class RequestDayAllocationConfiguration : IEntityTypeConfiguration<RequestDayAllocation>
{
    public void Configure(EntityTypeBuilder<RequestDayAllocation> b)
    {
        b.HasIndex(a => new { a.LeaveRequestId, a.Date }).IsUnique().HasFilter("\"LeaveRequestId\" IS NOT NULL");
        b.HasIndex(a => new { a.WfhRequestId, a.Date }).IsUnique().HasFilter("\"WfhRequestId\" IS NOT NULL");
        b.HasIndex(a => new { a.OrganizationId, a.BranchId, a.Date });
        b.ToTable(t => t.HasCheckConstraint(
            "CK_RequestDay_Parent",
            "num_nonnulls(\"LeaveRequestId\", \"WfhRequestId\") = 1 AND \"Days\" >= 0"));
    }
}

public class PayslipBranchAllocationConfiguration : IEntityTypeConfiguration<PayslipBranchAllocation>
{
    public void Configure(EntityTypeBuilder<PayslipBranchAllocation> b)
    {
        b.HasIndex(a => new { a.PaySlipLineItemId, a.SegmentStart, a.BranchId }).IsUnique();
        b.HasIndex(a => new { a.OrganizationId, a.BranchId, a.SegmentEnd });
        b.HasOne(a => a.PaySlip).WithMany().HasForeignKey(a => a.PaySlipId).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(a => a.LineItem).WithMany().HasForeignKey(a => a.PaySlipLineItemId).OnDelete(DeleteBehavior.Cascade);
    }
}