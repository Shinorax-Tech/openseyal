using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities.Leave;

namespace Seyal.Data.Configurations;

public sealed class OshLeaveRegisterEntryConfiguration : IEntityTypeConfiguration<OshLeaveRegisterEntry>
{
    public void Configure(EntityTypeBuilder<OshLeaveRegisterEntry> builder)
    {
        builder.Property(e => e.RecordJson).HasColumnType("jsonb").Metadata.SetMaxLength(null);
        builder.HasIndex(e => new { e.OrganizationId, e.EmployeeId, e.Year, e.Revision }).IsUnique();
        builder.HasOne(e => e.Employee).WithMany().HasForeignKey(e => e.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(e => e.Branch).WithMany().HasForeignKey(e => e.BranchId).OnDelete(DeleteBehavior.Restrict);
    }
}