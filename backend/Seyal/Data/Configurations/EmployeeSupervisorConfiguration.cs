using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities;

namespace Seyal.Data.Configurations;

public class EmployeeSupervisorConfiguration : IEntityTypeConfiguration<EmployeeSupervisor>
{
    public void Configure(EntityTypeBuilder<EmployeeSupervisor> b)
    {
        b.Property(x => x.Id).ValueGeneratedNever();
        b.HasIndex(x => new { x.OrganizationId, x.EmployeeId, x.SupervisorId }).IsUnique()
         .HasFilter("\"DeletedAt\" IS NULL");
        b.HasIndex(x => new { x.OrganizationId, x.SupervisorId });
        b.HasOne(x => x.Employee).WithMany(x => x.Supervisors)
         .HasForeignKey(x => new { x.EmployeeId, x.OrganizationId })
         .HasPrincipalKey(x => new { x.Id, x.OrganizationId })
         .OnDelete(DeleteBehavior.Restrict);
        b.HasOne(x => x.Supervisor).WithMany(x => x.SupervisedEmployees)
         .HasForeignKey(x => new { x.SupervisorId, x.OrganizationId })
         .HasPrincipalKey(x => new { x.Id, x.OrganizationId })
         .OnDelete(DeleteBehavior.Restrict);
        b.Property(x => x.Type).HasConversion<string>();
        b.ToTable(t => t.HasCheckConstraint("CK_EmployeeSupervisor_NotSelf", "\"EmployeeId\" <> \"SupervisorId\""));
    }
}