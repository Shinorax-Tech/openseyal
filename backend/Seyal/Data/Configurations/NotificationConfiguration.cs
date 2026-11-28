using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Notifications;

namespace Seyal.Data.Configurations;

public class NotificationTemplateConfiguration : IEntityTypeConfiguration<NotificationTemplate>
{
    public void Configure(EntityTypeBuilder<NotificationTemplate> builder)
    {
        builder.Property(n => n.EventType).HasConversion<string>();
        builder.Property(n => n.Channel).HasConversion<string>();

        builder.Property(n => n.SubjectTemplate).HasMaxLength(256);

        // Ensure a branch (or organization if BranchId is null) can only have ONE template per EventType + Channel combination
        builder.HasIndex(n => new { n.OrganizationId, n.BranchId, n.EventType, n.Channel })
               .IsUnique()
               .AreNullsDistinct(false)
               .HasFilter("\"DeletedAt\" IS NULL");
    }
}

public sealed class InAppNotificationConfiguration : IEntityTypeConfiguration<InAppNotification>
{
    public void Configure(EntityTypeBuilder<InAppNotification> builder)
    {
        builder.HasOne<Employee>().WithMany()
               .HasForeignKey(n => new { n.EmployeeId, n.OrganizationId })
               .HasPrincipalKey(e => new { e.Id, e.OrganizationId })
               .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne<Employee>().WithMany()
               .HasForeignKey(n => new { n.ActorEmployeeId, n.OrganizationId })
               .HasPrincipalKey(e => new { e.Id, e.OrganizationId })
               .OnDelete(DeleteBehavior.Restrict);
        builder.Property(n => n.EventType).HasConversion<string>();
        builder.Property(n => n.Category).HasConversion<string>();
        builder.Property(n => n.Priority).HasConversion<string>();
        builder.Property(n => n.Title).HasMaxLength(256);
        builder.Property(n => n.Body).HasMaxLength(2000);
        builder.Property(n => n.ActionUrl).HasMaxLength(512);
        builder.Property(n => n.EntityType).HasMaxLength(100);
        builder.Property(n => n.DeduplicationKey).HasMaxLength(256);
        builder.Property(n => n.MetadataJson).HasColumnType("jsonb").Metadata.SetMaxLength(null);
        builder.HasIndex(n => new { n.OrganizationId, n.EmployeeId, n.CreatedAt, n.Id })
               .IsDescending(false, false, true, true).HasFilter("\"ArchivedAt\" IS NULL");
        builder.HasIndex(n => new { n.OrganizationId, n.EmployeeId }, "IX_InAppNotifications_Unread")
               .HasFilter("\"ReadAt\" IS NULL AND \"ArchivedAt\" IS NULL");
        builder.HasIndex(n => new { n.OrganizationId, n.EmployeeId }, "IX_InAppNotifications_Unseen")
               .HasFilter("\"SeenAt\" IS NULL AND \"ArchivedAt\" IS NULL");
        builder.HasIndex(n => new { n.OrganizationId, n.EmployeeId, n.DeduplicationKey })
               .IsUnique().HasFilter("\"DeduplicationKey\" IS NOT NULL");
        builder.HasIndex(n => new { n.OrganizationId, n.EntityType, n.EntityId })
               .HasFilter("\"EntityId\" IS NOT NULL");
        builder.HasIndex(n => n.CreatedAt);
    }
}