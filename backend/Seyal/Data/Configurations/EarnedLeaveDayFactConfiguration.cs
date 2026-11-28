using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities.Leave;

namespace Seyal.Data.Configurations;

public sealed class EarnedLeaveDayFactConfiguration : IEntityTypeConfiguration<EarnedLeaveDayFact>
{
    public void Configure(EntityTypeBuilder<EarnedLeaveDayFact> builder)
    {
        builder.Property(f => f.Kind).HasConversion<string>();
        builder.Property(f => f.Evidence).HasMaxLength(500);
        builder.HasIndex(f => new { f.OrganizationId, f.EmployeeId, f.Date, f.Revision }).IsUnique();
    }
}