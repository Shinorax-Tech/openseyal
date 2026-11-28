using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities.Approvals;

namespace Seyal.Data.Configurations;

public class ApprovalRuleConfiguration : IEntityTypeConfiguration<ApprovalConfiguration>
{
    public void Configure(EntityTypeBuilder<ApprovalConfiguration> b)
    {
        b.HasIndex(x => new { x.OrganizationId, x.RequestType, x.EmployeeId, x.DepartmentId, x.BranchId })
         .IsUnique().AreNullsDistinct(false).HasFilter("\"DeletedAt\" IS NULL");
        b.ToTable(t => t.HasCheckConstraint(
            "CK_ApprovalConfiguration_OneScope",
            "num_nonnulls(\"EmployeeId\", \"DepartmentId\", \"BranchId\") <= 1"));
        b.Property(x => x.AdditionalApproverEmployeeIds).HasColumnType("uuid[]");
    }
}

public class ApprovalRoundConfiguration : IEntityTypeConfiguration<ApprovalRound>
{
    public void Configure(EntityTypeBuilder<ApprovalRound> b)
    {
        b.Property(x => x.ConfigurationSnapshot).HasColumnType("jsonb").Metadata.SetMaxLength(null);
        b.Property(x => x.OverrideReason).HasMaxLength(2000);
        b.HasIndex(x => new { x.OrganizationId, x.RequestType, x.TargetRequestId, x.Number }).IsUnique();
        b.HasIndex(x => new { x.OrganizationId, x.RequestType, x.TargetRequestId }).IsUnique()
         .HasFilter("\"IsCurrent\"");
        b.HasOne(x => x.LeaveRequest).WithMany(x => x.ApprovalRounds).HasForeignKey(x => x.LeaveRequestId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.WfhRequest).WithMany(x => x.ApprovalRounds).HasForeignKey(x => x.WfhRequestId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.RegularizationRequest).WithMany(x => x.ApprovalRounds)
         .HasForeignKey(x => x.RegularizationRequestId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ReimbursementClaim).WithMany(x => x.ApprovalRounds).HasForeignKey(x => x.ReimbursementClaimId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ResignationRequest).WithMany(x => x.ApprovalRounds).HasForeignKey(x => x.ResignationRequestId)
         .OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint(
            "CK_ApprovalRound_Parent",
            "\"RequestType\" BETWEEN 0 AND 4 AND num_nonnulls(\"LeaveRequestId\", \"WfhRequestId\", \"RegularizationRequestId\", \"ReimbursementClaimId\", \"ResignationRequestId\") = 1 AND " +
            "CASE \"RequestType\" WHEN 0 THEN \"LeaveRequestId\" WHEN 1 THEN \"WfhRequestId\" WHEN 2 THEN \"RegularizationRequestId\" WHEN 3 THEN \"ReimbursementClaimId\" WHEN 4 THEN \"ResignationRequestId\" END = \"TargetRequestId\""));
    }
}

public class RequestApprovalStepConfiguration : IEntityTypeConfiguration<RequestApprovalStep>
{
    public void Configure(EntityTypeBuilder<RequestApprovalStep> b)
    {
        b.HasIndex(x => new { x.OrganizationId, x.ApprovalRoundId, x.ApproverEmployeeId }).IsUnique();
        b.HasIndex(x => new { x.OrganizationId, x.ApproverEmployeeId, x.Status });
        b.HasOne(x => x.Round).WithMany(x => x.Steps).HasForeignKey(x => x.ApprovalRoundId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.ApproverEmployee).WithMany().HasForeignKey(x => x.ApproverEmployeeId)
         .OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Comments).HasMaxLength(2000);
        b.Property(x => x.ApproverTitle).HasMaxLength(2000);
    }
}