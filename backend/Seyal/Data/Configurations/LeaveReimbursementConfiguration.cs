using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Entities.Onboarding;
using File = Seyal.Domain.Entities.File;

namespace Seyal.Data.Configurations;

public class LeaveBalanceConfiguration : IEntityTypeConfiguration<LeaveBalance>
{
    public void Configure(EntityTypeBuilder<LeaveBalance> builder)
    {
        builder.Property(l => l.LeaveType).HasConversion<string>();
        builder.HasIndex(l => new { l.OrganizationId, l.EmployeeId, l.LeaveType }).IsUnique();
    }
}

public class LeaveTransactionConfiguration : IEntityTypeConfiguration<LeaveTransaction>
{
    public void Configure(EntityTypeBuilder<LeaveTransaction> builder)
    {
        builder.Property(l => l.LeaveType).HasConversion<string>();
        builder.Property(l => l.Type).HasConversion<string>();

        builder.HasIndex(l => new { l.OrganizationId, l.EmployeeId });
        builder.HasIndex(l => l.ReferenceId);
    }
}

public class LeaveRequestConfiguration : IEntityTypeConfiguration<LeaveRequest>
{
    public void Configure(EntityTypeBuilder<LeaveRequest> builder)
    {
        builder.HasOne(l => l.Employee).WithMany(e => e.LeaveRequests).HasForeignKey(l => l.EmployeeId)
               .OnDelete(DeleteBehavior.Restrict);
        builder.Property(l => l.Status).HasConversion<string>();
        builder.Property(l => l.Type).HasConversion<string>();
        builder.Property(l => l.Reason).HasMaxLength(1024);
        builder.Property(l => l.RejectedReason).HasMaxLength(2000);

        builder.HasOne(l => l.ApprovedBy)
               .WithMany(e => e.ApprovedLeaveRequests)
               .HasForeignKey(l => l.ApprovedById)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(l => l.Proof)
               .WithMany()
               .HasForeignKey(l => l.ProofId)
               .OnDelete(DeleteBehavior.SetNull);
    }
}

public class FileConfiguration : IEntityTypeConfiguration<File>
{
    public void Configure(EntityTypeBuilder<File> builder)
    {
        builder.Property(f => f.FileType).HasConversion<string>();
        builder.Property(f => f.Purpose).HasConversion<string>();
        builder.Property(f => f.VerificationStatus).HasConversion<string>();

        builder.Property(f => f.ObjectKey).HasMaxLength(1024);
        builder.Property(f => f.Name).HasMaxLength(512);
        builder.Property(f => f.ContentType).HasMaxLength(128);
        builder.Property(f => f.VerificationNotes).HasMaxLength(1024);

        builder.HasOne(f => f.UploadedBy)
               .WithMany()
               .HasForeignKey(f => f.UploadedById)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne<CandidateOnboarding>().WithMany()
               .HasForeignKey(f => f.UploadedByCandidateId).OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(f => f.VerifiedBy)
               .WithMany(e => e.VerifiedFiles)
               .HasForeignKey(f => f.VerifiedById)
               .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne<BranchDocumentRequirement>().WithMany().HasForeignKey(f => f.RequirementId)
               .OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(f => new { f.OrganizationId, f.EmployeeId, f.RequirementId }).IsUnique()
               .HasFilter("\"DeletedAt\" IS NULL AND \"RequirementId\" IS NOT NULL AND \"EmployeeId\" IS NOT NULL");
        builder.HasIndex(f => new { f.OrganizationId, f.EmployeeId, f.Purpose });
        builder.HasIndex(f => new { f.OrganizationId, f.VerificationStatus });
    }
}

public class LeavePolicyConfiguration : IEntityTypeConfiguration<LeavePolicy>
{
    public void Configure(EntityTypeBuilder<LeavePolicy> builder)
    {
        builder.Property(l => l.Type).HasConversion<string>();
        builder.Property(l => l.Frequency).HasConversion<string>();
        builder.Property(l => l.ResetMonth).HasDefaultValue(1);
        builder.ToTable(t => t.HasCheckConstraint("CK_LeavePolicies_ResetMonth", "\"ResetMonth\" BETWEEN 1 AND 12"));
        builder.ToTable(t => t.HasCheckConstraint("CK_LeavePolicies_NoEarned", "\"Type\" <> 'Earned'"));

        builder.HasIndex(l => new { l.OrganizationId, l.BranchId, l.Type })
               .IsUnique()
               .AreNullsDistinct(false)
               .HasFilter("\"DeletedAt\" IS NULL");
    }
}