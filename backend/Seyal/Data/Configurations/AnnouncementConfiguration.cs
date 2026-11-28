using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities.Announcements;

namespace Seyal.Data.Configurations;

public class AnnouncementConfiguration : IEntityTypeConfiguration<Announcement>
{
    public void Configure(EntityTypeBuilder<Announcement> b)
    {
        b.Property(x => x.Title).HasMaxLength(256);
        b.Property(x => x.Content).HasMaxLength(10000);
        b.Property(x => x.Status).HasConversion<string>();
        b.Property(x => x.Priority).HasConversion<string>();
        b.Property(x => x.PublicationFailure).HasConversion<string>();
        b.HasIndex(x => new { x.OrganizationId, x.Status, x.PublishedAt });
        b.HasIndex(x => new { x.Status, x.ScheduledFor }).HasFilter("\"DeletedAt\" IS NULL");
        b.HasOne(x => x.AuthorEmployee).WithMany().HasForeignKey(x => x.AuthorEmployeeId)
         .OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t =>
        {
            t.HasCheckConstraint(
                "CK_Announcement_Publication",
                "\"Status\" <> 'Published' OR \"PublishedAt\" IS NOT NULL");
            t.HasCheckConstraint(
                "CK_Announcement_Schedule",
                "\"Status\" <> 'Scheduled' OR \"ScheduledFor\" IS NOT NULL");
            t.HasCheckConstraint(
                "CK_Announcement_Expiry",
                "\"ExpiresAt\" IS NULL OR \"PublishedAt\" IS NULL OR \"ExpiresAt\" > \"PublishedAt\"");
        });
    }
}

public class AnnouncementBranchTargetConfiguration : IEntityTypeConfiguration<AnnouncementBranchTarget>
{
    public void Configure(EntityTypeBuilder<AnnouncementBranchTarget> b)
    {
        b.HasIndex(x => new { x.OrganizationId, x.AudienceGroupId, x.BranchId }).IsUnique();
        b.HasOne(x => x.AudienceGroup).WithMany(x => x.BranchTargets)
         .HasForeignKey(x => new { x.AudienceGroupId, x.AnnouncementId, x.OrganizationId })
         .HasPrincipalKey(x => new { x.Id, x.AnnouncementId, x.OrganizationId }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Announcement).WithMany(x => x.BranchTargets).HasForeignKey(x => x.AnnouncementId)
         .OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AnnouncementDepartmentTargetConfiguration : IEntityTypeConfiguration<AnnouncementDepartmentTarget>
{
    public void Configure(EntityTypeBuilder<AnnouncementDepartmentTarget> b)
    {
        b.HasIndex(x => new { x.OrganizationId, x.AudienceGroupId, x.DepartmentId }).IsUnique();
        b.HasOne(x => x.AudienceGroup).WithMany(x => x.DepartmentTargets)
         .HasForeignKey(x => new { x.AudienceGroupId, x.AnnouncementId, x.OrganizationId })
         .HasPrincipalKey(x => new { x.Id, x.AnnouncementId, x.OrganizationId }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Announcement).WithMany(x => x.DepartmentTargets).HasForeignKey(x => x.AnnouncementId)
         .OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Department).WithMany().HasForeignKey(x => x.DepartmentId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AnnouncementDesignationTargetConfiguration : IEntityTypeConfiguration<AnnouncementDesignationTarget>
{
    public void Configure(EntityTypeBuilder<AnnouncementDesignationTarget> b)
    {
        b.HasIndex(x => new { x.OrganizationId, x.AudienceGroupId, x.DesignationId }).IsUnique();
        b.HasOne(x => x.AudienceGroup).WithMany(x => x.DesignationTargets)
         .HasForeignKey(x => new { x.AudienceGroupId, x.AnnouncementId, x.OrganizationId })
         .HasPrincipalKey(x => new { x.Id, x.AnnouncementId, x.OrganizationId }).OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Announcement).WithMany(x => x.DesignationTargets).HasForeignKey(x => x.AnnouncementId)
         .OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Designation).WithMany().HasForeignKey(x => x.DesignationId).OnDelete(DeleteBehavior.Restrict);
    }
}

public class AnnouncementReceiptConfiguration : IEntityTypeConfiguration<AnnouncementReceipt>
{
    public void Configure(EntityTypeBuilder<AnnouncementReceipt> b)
    {
        b.HasIndex(x => new { x.OrganizationId, x.AnnouncementId, x.EmployeeId }).IsUnique();
        b.HasOne(x => x.Announcement).WithMany(x => x.Receipts).HasForeignKey(x => x.AnnouncementId)
         .OnDelete(DeleteBehavior.Cascade);
        b.HasOne(x => x.Employee).WithMany().HasForeignKey(x => x.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint(
            "CK_AnnouncementReceipt_Read",
            "\"AcknowledgedAt\" IS NULL OR \"ReadAt\" IS NOT NULL"));
    }
}

public class AnnouncementAudienceGroupConfiguration : IEntityTypeConfiguration<AnnouncementAudienceGroup>
{
    public void Configure(EntityTypeBuilder<AnnouncementAudienceGroup> b)
    {
        b.HasIndex(x => new { x.OrganizationId, x.AnnouncementId, x.Position });
        b.HasOne(x => x.Announcement).WithMany(x => x.AudienceGroups).HasForeignKey(x => x.AnnouncementId)
         .OnDelete(DeleteBehavior.Cascade);
    }
}