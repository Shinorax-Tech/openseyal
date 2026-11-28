using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities.Leave;

namespace Seyal.Data.Configurations;

public sealed class EarnedLeaveBenefitScheduleConfiguration : IEntityTypeConfiguration<EarnedLeaveBenefitSchedule>
{
    public void Configure(EntityTypeBuilder<EarnedLeaveBenefitSchedule> builder)
    {
        builder.Property(p => p.CreditFrequency).HasConversion<string>();
        builder.Property(p => p.FirstCredit).HasConversion<string>();
        builder.HasIndex(p => new { p.OrganizationId, p.BranchId, p.EffectiveFrom })
               .IsUnique().AreNullsDistinct(false);
    }
}