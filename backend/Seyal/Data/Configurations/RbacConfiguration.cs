using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities;

namespace Seyal.Data.Configurations;

public class RoleConfiguration : IEntityTypeConfiguration<Role>
{
    public void Configure(EntityTypeBuilder<Role> builder)
    {
        builder.HasIndex(r => new { r.OrganizationId, r.Name }).IsUnique();
        builder.HasAlternateKey(r => new { r.Id, r.OrganizationId });
    }
}

public class RolePermissionConfiguration : IEntityTypeConfiguration<RolePermission>
{
    public void Configure(EntityTypeBuilder<RolePermission> builder)
    {
        builder.HasIndex(rp => new { rp.RoleId, rp.PermissionName }).IsUnique();
    }
}

public class UserRoleConfiguration : IEntityTypeConfiguration<UserRole>
{
    public void Configure(EntityTypeBuilder<UserRole> builder)
    {
        builder.HasIndex(ur => new
                   { ur.OrganizationId, ur.UserId, ur.RoleId, ur.BranchId, ur.DepartmentId, ur.DirectReportsOnly })
               .IsUnique().AreNullsDistinct(false).HasFilter("\"DeletedAt\" IS NULL");
        builder.HasIndex(ur => new { ur.OrganizationId, ur.UserId });
        builder.HasOne(ur => ur.Branch).WithMany()
               .HasForeignKey(ur => new { ur.BranchId, ur.OrganizationId })
               .HasPrincipalKey(b => new { b.Id, b.OrganizationId })
               .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(ur => ur.Department).WithMany()
               .HasForeignKey(ur => new { ur.DepartmentId, ur.BranchId, ur.OrganizationId })
               .HasPrincipalKey(d => new { d.Id, d.BranchId, d.OrganizationId }).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint(
            "CK_UserRole_Scope",
            "(\"DepartmentId\" IS NULL OR \"BranchId\" IS NOT NULL) AND (NOT \"DirectReportsOnly\" OR (\"BranchId\" IS NULL AND \"DepartmentId\" IS NULL))"));

        // A role assignment must be in the same organization as its role. The composite
        // foreign key makes that invariant enforceable by PostgreSQL as well as EF.
        builder.HasOne(ur => ur.Role)
               .WithMany(r => r.UserRoles)
               .HasForeignKey(ur => new { ur.RoleId, ur.OrganizationId })
               .HasPrincipalKey(r => new { r.Id, r.OrganizationId })
               .OnDelete(DeleteBehavior.Cascade);
    }
}

public class InvitationConfiguration : IEntityTypeConfiguration<Invitation>
{
    public void Configure(EntityTypeBuilder<Invitation> builder)
    {
        builder.Property(i => i.Status).HasConversion<string>();

        builder.Property(i => i.FirstName).HasMaxLength(200);
        builder.Property(i => i.LastName).HasMaxLength(200);

        builder.HasOne(i => i.Department).WithMany()
               .HasForeignKey(i => new { i.DepartmentId, i.BranchId, i.OrganizationId })
               .HasPrincipalKey(d => new { d.Id, d.BranchId, d.OrganizationId }).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Designation).WithMany().HasForeignKey(i => i.DesignationId)
               .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.Shift).WithMany().HasForeignKey(i => i.ShiftId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(i => i.WorkWeekProfile).WithMany().HasForeignKey(i => i.WorkWeekProfileId)
               .OnDelete(DeleteBehavior.Restrict);
        builder.Property(i => i.Token).HasMaxLength(1024);
        builder.Property(i => i.CustomEmployeeCode).HasMaxLength(64);

        builder.HasIndex(i => i.Token).IsUnique();
        builder.HasIndex(i => new { i.Email, i.OrganizationId });
        builder.HasIndex(i => i.OrganizationId);
        builder.HasIndex(i => i.Email);
        builder.HasIndex(i => i.BranchId);

        builder.HasOne(i => i.Branch)
               .WithMany()
               .HasForeignKey(i => i.BranchId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}

public class InvitationRoleConfiguration : IEntityTypeConfiguration<InvitationRole>
{
    public void Configure(EntityTypeBuilder<InvitationRole> b)
    {
        b.ToTable("InvitationRole");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasOne(x => x.Invitation).WithMany(x => x.RoleAssignments).HasForeignKey(x => x.InvitationId);
        b.HasOne(x => x.Role).WithMany(r => r.InvitationRoles).HasForeignKey(x => x.RoleId)
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Branch).WithMany().HasForeignKey(x => x.BranchId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Department).WithMany()
         .HasForeignKey(x => new { x.DepartmentId, x.BranchId, x.OrganizationId })
         .HasPrincipalKey(x => new { x.Id, x.BranchId, x.OrganizationId }).OnDelete(DeleteBehavior.Restrict);
        b.HasIndex(x => new { x.InvitationId, x.RoleId, x.BranchId, x.DepartmentId, x.DirectReportsOnly })
         .IsUnique().AreNullsDistinct(false);
        b.ToTable(t => t.HasCheckConstraint(
            "CK_InvitationRole_Scope",
            "(\"DepartmentId\" IS NULL OR \"BranchId\" IS NOT NULL) AND (NOT \"DirectReportsOnly\" OR (\"BranchId\" IS NULL AND \"DepartmentId\" IS NULL))"));
    }
}

public class InvitationSupervisorConfiguration : IEntityTypeConfiguration<InvitationSupervisor>
{
    public void Configure(EntityTypeBuilder<InvitationSupervisor> b)
    {
        b.ToTable("InvitationSupervisor");
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasOne(x => x.Invitation).WithMany(x => x.Supervisors).HasForeignKey(x => x.InvitationId);
        b.HasOne(x => x.Supervisor).WithMany().HasForeignKey(x => x.SupervisorId).OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Type).HasConversion<string>();
        b.HasIndex(x => new { x.InvitationId, x.SupervisorId }).IsUnique();
    }
}