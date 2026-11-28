using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Notifications;

namespace Seyal.Data.Configurations;

public class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public void Configure(EntityTypeBuilder<Organization> builder)
    {
        builder.Property(c => c.AuthorizationRevision).HasDefaultValue(0L);
        builder.Property<bool>("Singleton").HasComputedColumnSql("true", true);
        builder.HasIndex("Singleton").IsUnique();
        builder.Property(c => c.Type).HasConversion<string>();
        builder.Property(c => c.Status).HasConversion<string>();

        builder.Property(c => c.Website).HasMaxLength(1024);
        builder.Property(c => c.LegalName).HasMaxLength(200);
        builder.Property(c => c.RegistrationNumber).HasMaxLength(100);
        builder.Property(c => c.EmailDomain).HasMaxLength(255);

        // 1-to-1: Organization has one Owner (User)
        builder.HasOne(c => c.Owner)
               .WithOne(u => u.OwnedOrganization)
               .HasForeignKey<Organization>(c => c.OwnerId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}

public class UserConfiguration : IEntityTypeConfiguration<User>
{
    public void Configure(EntityTypeBuilder<User> builder)
    {
        builder.Property(u => u.AuthorizationRevision).HasDefaultValue(0L);
        builder.HasIndex(u => u.ClerkId).IsUnique();
        builder.HasIndex(u => u.Email).IsUnique().HasFilter("\"DeletedAt\" IS NULL");
        builder.HasIndex(u => u.OrganizationId);
        builder.HasOne(u => u.Organization).WithMany(o => o.Users)
               .HasForeignKey(u => u.OrganizationId).OnDelete(DeleteBehavior.NoAction);
    }
}

public class EmployeeConfiguration : IEntityTypeConfiguration<Employee>
{
    public void Configure(EntityTypeBuilder<Employee> builder)
    {
        builder.HasIndex(e => e.OrganizationId);

        builder.Property(e => e.Status).HasConversion<string>();

        builder.Property(e => e.EmployeeCode)
               .HasMaxLength(64);

        builder.HasIndex(e => new { e.OrganizationId, e.EmployeeCode })
               .IsUnique()
               .HasFilter("\"DeletedAt\" IS NULL AND \"EmployeeCode\" IS NOT NULL");

        // 1-to-1: Employee to User
        builder.HasOne(e => e.User)
               .WithOne(u => u.Employee)
               .HasForeignKey<Employee>(e => e.UserId);

        builder.Property(e => e.NotificationPreferences)
               .HasColumnType("jsonb")
               .HasConversion(new JsonValueConverter<NotificationPreferences>());
    }
}

public class BranchConfiguration : IEntityTypeConfiguration<Branch>
{
    public void Configure(EntityTypeBuilder<Branch> builder)
    {
        builder.Property(x => x.Currency).HasConversion<string>().HasMaxLength(256);
        builder.HasAlternateKey(b => new { b.Id, b.OrganizationId });
        builder.HasIndex(b => b.OrganizationId);
        builder.HasIndex(b => new { b.OrganizationId, b.Code }).IsUnique();

        builder.Property(b => b.EmployeeCodePattern)
               .HasMaxLength(128)
               .HasDefaultValue("{BRANCH_CODE}-{SEQ:4}");

        builder.HasOne(b => b.WorkWeekProfile)
               .WithMany(w => w.Branches)
               .HasForeignKey(b => b.WorkWeekProfileId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(b => b.EmployeeCodeSequence)
               .WithOne(s => s.Branch)
               .HasForeignKey<BranchEmployeeCodeSequence>(s => s.BranchId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.Property(b => b.NotificationOverrides)
               .HasColumnType("jsonb")
               .HasConversion(new JsonValueConverter<NotificationPreferences>());
    }
}

public class BranchEmployeeCodeSequenceConfiguration : IEntityTypeConfiguration<BranchEmployeeCodeSequence>
{
    public void Configure(EntityTypeBuilder<BranchEmployeeCodeSequence> builder)
    {
        builder.HasAlternateKey(s => s.BranchId);
        builder.HasIndex(s => new { s.OrganizationId, s.BranchId }).IsUnique();

        builder.HasOne(s => s.Organization)
               .WithMany(c => c.BranchEmployeeCodeSequences)
               .HasForeignKey(s => s.OrganizationId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}

public class BranchCronExecutionConfiguration : IEntityTypeConfiguration<BranchCronExecution>
{
    public void Configure(EntityTypeBuilder<BranchCronExecution> builder)
    {
        builder.HasIndex(x => x.BranchId).IsUnique();
        builder.HasIndex(x => x.OrganizationId);

        builder.HasOne(x => x.Branch)
               .WithMany()
               .HasForeignKey(x => x.BranchId)
               .OnDelete(DeleteBehavior.Cascade);
    }
}

public class ContactConfiguration : IEntityTypeConfiguration<Contact>
{
    public void Configure(EntityTypeBuilder<Contact> builder)
    {
        builder.HasIndex(c => c.OrganizationId);

        builder.HasIndex(c => c.UserId).IsUnique();
        builder.HasIndex(c => c.EmployeeId).IsUnique();
        builder.HasIndex(c => c.TargetOrganizationId).IsUnique();

        builder.HasOne(c => c.User)
               .WithOne(u => u.Contact)
               .HasForeignKey<Contact>(c => c.UserId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(c => c.Employee)
               .WithOne(e => e.Contact)
               .HasForeignKey<Contact>(c => c.EmployeeId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(c => c.TargetOrganization)
               .WithOne(cmp => cmp.Contact)
               .HasForeignKey<Contact>(c => c.TargetOrganizationId)
               .OnDelete(DeleteBehavior.Cascade);

        builder.HasOne(c => c.Organization)
               .WithMany()
               .HasForeignKey(c => c.OrganizationId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}

public class AddressConfiguration : IEntityTypeConfiguration<Address>
{
    public void Configure(EntityTypeBuilder<Address> builder)
    {
        builder.HasIndex(a => a.EmployeeId).IsUnique();
        builder.HasIndex(a => a.OrganizationId).IsUnique();
        builder.HasIndex(a => a.BranchId).IsUnique();
    }
}

public class DepartmentConfiguration : IEntityTypeConfiguration<Department>
{
    public void Configure(EntityTypeBuilder<Department> builder)
    {
        builder.HasIndex(d => d.OrganizationId);
        builder.HasIndex(d => d.BranchId);

        builder.HasOne(d => d.Branch)
               .WithMany(b => b.Departments)
               .HasForeignKey(d => d.BranchId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => new { d.OrganizationId, d.BranchId, d.Name })
               .IsUnique()
               .HasFilter("\"DeletedAt\" IS NULL");
    }
}

public class DesignationConfiguration : IEntityTypeConfiguration<Designation>
{
    public void Configure(EntityTypeBuilder<Designation> builder)
    {
        builder.HasIndex(d => d.OrganizationId);
        builder.HasIndex(d => d.DepartmentId);

        builder.HasOne(d => d.Department)
               .WithMany(dept => dept.Designations)
               .HasForeignKey(d => d.DepartmentId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(d => d.ParentDesignation)
               .WithMany(d => d.SubDesignations)
               .HasForeignKey(d => d.ParentDesignationId)
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasIndex(d => new { d.OrganizationId, d.DepartmentId, d.ParentDesignationId, d.Title })
               .IsUnique()
               .AreNullsDistinct(false)
               .HasFilter("\"DeletedAt\" IS NULL");
    }
}

public class ProfileImageConfiguration : IEntityTypeConfiguration<ProfileImage>
{
    public void Configure(EntityTypeBuilder<ProfileImage> builder)
    {
        builder.Property(p => p.Type).HasConversion<string>();
        builder.Property(p => p.ObjectKey).HasMaxLength(1024);

        builder.HasIndex(p => p.UserId).IsUnique();
        builder.HasIndex(p => p.OrganizationId).IsUnique();
        builder.HasIndex(p => p.EmployeeId).IsUnique();
        builder.HasIndex(p => p.ContactId).IsUnique();
        builder.HasIndex(p => p.DesignationId).IsUnique();
        builder.HasIndex(p => p.DepartmentId).IsUnique();
    }
}

public class EmployeeSeparationConfiguration : IEntityTypeConfiguration<EmployeeSeparation>
{
    public void Configure(EntityTypeBuilder<EmployeeSeparation> builder)
    {
        builder.HasIndex(s => new { s.OrganizationId, s.EmployeeId });

        builder.Property(s => s.SeparationType).HasConversion<string>();
        builder.Property(s => s.Reason).HasMaxLength(1024);

        builder.HasOne(s => s.UpdatedBy)
               .WithMany()
               .HasForeignKey(s => s.UpdatedById)
               .OnDelete(DeleteBehavior.Restrict);
    }
}