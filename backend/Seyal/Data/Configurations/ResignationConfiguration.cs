using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities;

namespace Seyal.Data.Configurations;

public class ResignationRequestConfiguration : IEntityTypeConfiguration<ResignationRequest>
{
    public void Configure(EntityTypeBuilder<ResignationRequest> b)
    {
        b.Property(r => r.Status).HasConversion<string>();
        b.Property(r => r.Reason).HasMaxLength(1024);
        b.Property(r => r.RejectedReason).HasMaxLength(2000);
        b.Property(r => r.WithdrawalReason).HasMaxLength(2000);
        b.Property(r => r.WithdrawalRejectedReason).HasMaxLength(2000);
        b.Property(r => r.EmployeeComments).HasMaxLength(2048);
        b.HasIndex(r => new { r.OrganizationId, r.EmployeeId }).IsUnique()
         .HasFilter("\"DeletedAt\" IS NULL AND \"Status\" IN ('Pending', 'Approved', 'WithdrawalPending')");
        b.HasIndex(r => new { r.OrganizationId, r.BranchId, r.NoticeDate });
        b.HasIndex(r => r.EmployeeSeparationId).IsUnique().HasFilter("\"EmployeeSeparationId\" IS NOT NULL");
        b.HasOne(r => r.Employee).WithMany(e => e.ResignationRequests).HasForeignKey(r => r.EmployeeId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(r => r.ApprovedBy).WithMany().HasForeignKey(r => r.ApprovedById).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(r => r.RejectedBy).WithMany().HasForeignKey(r => r.RejectedById).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(r => r.WithdrawalReviewedBy).WithMany().HasForeignKey(r => r.WithdrawalReviewedById)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(r => r.EmployeeSeparation).WithMany().HasForeignKey(r => r.EmployeeSeparationId)
         .OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t =>
        {
            t.HasCheckConstraint(
                "CK_Resignation_Dates",
                "\"RequestedLastWorkingDay\" >= \"NoticeDate\" AND (\"ApprovedLastWorkingDay\" IS NULL OR \"ApprovedLastWorkingDay\" >= \"NoticeDate\")");
            t.HasCheckConstraint(
                "CK_Resignation_Notice",
                "\"NoticePeriodDaysRequired\" >= 0 AND \"NoticePeriodDaysServed\" >= 0");
        });
    }
}

public class ResignationPolicyConfiguration : IEntityTypeConfiguration<ResignationPolicy>
{
    public void Configure(EntityTypeBuilder<ResignationPolicy> b)
    {
        b.HasIndex(p => new { p.OrganizationId, p.BranchId }).IsUnique().AreNullsDistinct(false)
         .HasFilter("\"DeletedAt\" IS NULL");
        b.HasOne(p => p.Branch).WithMany().HasForeignKey(p => p.BranchId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint(
            "CK_ResignationPolicy_Notice",
            "\"RequiredNoticeDays\" >= 0 AND \"RequiredNoticeDays\" <= 3650"));
    }
}

public class SettlementSeparationConfiguration : IEntityTypeConfiguration<PaySlip>
{
    public void Configure(EntityTypeBuilder<PaySlip> b)
    {
        b.HasOne(p => p.EmployeeSeparation).WithMany().HasForeignKey(p => p.EmployeeSeparationId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(p => new { p.OrganizationId, p.EmployeeSeparationId }).IsUnique()
         .HasFilter("\"DeletedAt\" IS NULL AND \"EmployeeSeparationId\" IS NOT NULL AND \"Status\" <> 3");
    }
}