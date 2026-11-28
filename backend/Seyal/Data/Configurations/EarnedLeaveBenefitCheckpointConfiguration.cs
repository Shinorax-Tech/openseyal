using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities.Leave;

namespace Seyal.Data.Configurations;

public sealed class EarnedLeaveBenefitCheckpointConfiguration : IEntityTypeConfiguration<EarnedLeaveBenefitCheckpoint>
{
    public void Configure(EntityTypeBuilder<EarnedLeaveBenefitCheckpoint> builder)
        => builder.HasIndex(c => new { c.OrganizationId, c.EmployeeId }).IsUnique();
}