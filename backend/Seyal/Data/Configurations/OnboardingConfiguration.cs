using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Onboarding;

namespace Seyal.Data.Configurations;

public class BranchDocumentRequirementConfiguration : IEntityTypeConfiguration<BranchDocumentRequirement>
{
    public void Configure(EntityTypeBuilder<BranchDocumentRequirement> b)
    {
        b.Property(x => x.Name).HasMaxLength(200);
        b.Property(x => x.Description).HasMaxLength(2000);
        b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OrganizationId, x.BranchId, x.Name }).IsUnique().AreNullsDistinct(false)
         .HasFilter("\"DeletedAt\" IS NULL");
        b.ToTable(t => t.HasCheckConstraint(
            "CK_DocumentRequirement_Limits",
            "\"MaxFileSizeMb\" BETWEEN 1 AND 20 AND \"AllowedFileTypes\" BETWEEN 1 AND 3"));
    }
}

public class OnboardingTemplateConfiguration : IEntityTypeConfiguration<OnboardingTemplate>
{
    public void Configure(EntityTypeBuilder<OnboardingTemplate> b)
    {
        b.Property(x => x.Name).HasMaxLength(200);
        b.Property(x => x.SubjectTemplate).HasMaxLength(1000);
        b.Property(x => x.BodyTemplate).HasMaxLength(100000);
        b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OrganizationId, x.BranchId, x.Type }).IsUnique().AreNullsDistinct(false)
         .HasFilter("\"DeletedAt\" IS NULL AND \"IsDefault\" = TRUE");
    }
}

public class CandidateOnboardingConfiguration : IEntityTypeConfiguration<CandidateOnboarding>
{
    public void Configure(EntityTypeBuilder<CandidateOnboarding> b)
    {
        b.Property(x => x.FirstName).HasMaxLength(200);
        b.Property(x => x.LastName).HasMaxLength(200);
        b.Property(x => x.Email).HasMaxLength(320);
        b.Property(x => x.Phone).HasMaxLength(50);
        b.Property(x => x.MagicTokenHash).HasMaxLength(64);
        b.Property(x => x.RevokeReason).HasMaxLength(2000);
        b.Property(x => x.CustomEmployeeCode).HasMaxLength(64);
        b.Property(x => x.Details).HasConversion(new JsonValueConverter<CandidateDetails>()).HasColumnType("jsonb")
         .Metadata.SetValueComparer(new JsonValueComparer<CandidateDetails>());
        b.Property(x => x.SalaryComponents).HasConversion(new JsonValueConverter<List<OfferComponent>>())
         .HasColumnType("jsonb").Metadata.SetValueComparer(new JsonValueComparer<List<OfferComponent>>());
        b.Property(x => x.AdditionalSalaryLines).HasConversion(new JsonValueConverter<List<OfferSalaryLine>>())
         .HasColumnType("jsonb").Metadata.SetValueComparer(new JsonValueComparer<List<OfferSalaryLine>>());
        b.Property(x => x.SalaryBreakdown).HasConversion(new JsonValueConverter<OfferSalarySnapshot>())
         .HasColumnType("jsonb").Metadata.SetValueComparer(new JsonValueComparer<OfferSalarySnapshot>());
        b.Property(x => x.RoleAssignments).HasConversion(new JsonValueConverter<List<CandidateRole>>())
         .HasColumnType("jsonb").Metadata.SetValueComparer(new JsonValueComparer<List<CandidateRole>>());
        b.Property(x => x.Supervisors).HasConversion(new JsonValueConverter<List<CandidateSupervisor>>())
         .HasColumnType("jsonb").Metadata.SetValueComparer(new JsonValueComparer<List<CandidateSupervisor>>());
        b.Property(x => x.Handoff!).HasConversion(new JsonValueConverter<CandidateHandoff>()).HasColumnType("jsonb")
         .Metadata.SetValueComparer(new JsonValueComparer<CandidateHandoff>());
        b.HasOne<Branch>().WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Department>().WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Designation>().WithMany().HasForeignKey(x => x.DesignationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Shift>().WithMany().HasForeignKey(x => x.ShiftId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<WorkWeekProfile>().WithMany().HasForeignKey(x => x.WorkWeekProfileId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<OnboardingTemplate>().WithMany().HasForeignKey(x => x.OfferTemplateId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<OnboardingTemplate>().WithMany().HasForeignKey(x => x.JoiningTemplateId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Invitation>().WithMany().HasForeignKey(x => x.InvitationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Employee>().WithMany().HasForeignKey(x => x.ConvertedEmployeeId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Employee>().WithMany().HasForeignKey(x => x.CreatedById).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OrganizationId, x.BranchId, x.Status });
        b.HasIndex(x => x.MagicTokenHash).IsUnique().HasFilter("\"MagicTokenHash\" IS NOT NULL");
        b.HasIndex(x => x.InvitationId).IsUnique().HasFilter("\"InvitationId\" IS NOT NULL");
        b.Ignore(x => x.LastAccessedAt);
    }
}

public class CandidateDocumentConfiguration : IEntityTypeConfiguration<CandidateDocument>
{
    public void Configure(EntityTypeBuilder<CandidateDocument> b)
    {
        b.HasOne(x => x.CandidateOnboarding).WithMany(x => x.Documents).HasForeignKey(x => x.CandidateOnboardingId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne<BranchDocumentRequirement>().WithMany().HasForeignKey(x => x.RequirementId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.File).WithMany().HasForeignKey(x => x.FileId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Employee>().WithMany().HasForeignKey(x => x.VerifiedById).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.RejectionReason).HasMaxLength(2000);
        b.HasIndex(x => new { x.OrganizationId, x.CandidateOnboardingId, x.RequirementId }).IsUnique()
         .HasFilter("\"IsCurrent\" = TRUE AND \"DeletedAt\" IS NULL");
    }
}

public class OnboardingDispatchConfiguration : IEntityTypeConfiguration<OnboardingDispatch>
{
    public void Configure(EntityTypeBuilder<OnboardingDispatch> b)
    {
        b.HasOne<CandidateOnboarding>().WithMany().HasForeignKey(x => x.CandidateOnboardingId)
         .OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.ProtectedPayload).HasMaxLength(1000000);
        b.HasIndex(x => new { x.CompletedAt, x.NextAttemptAt });
    }
}

public class CandidatePortalActivityConfiguration : IEntityTypeConfiguration<CandidatePortalActivity>
{
    public void Configure(EntityTypeBuilder<CandidatePortalActivity> b)
    {
        b.HasOne<CandidateOnboarding>().WithMany().HasForeignKey(x => x.CandidateOnboardingId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.OrganizationId, x.CandidateOnboardingId }).IsUnique();
    }
}