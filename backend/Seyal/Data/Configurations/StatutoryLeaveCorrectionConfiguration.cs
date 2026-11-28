using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities.Leave;

namespace Seyal.Data.Configurations;

public sealed class StatutoryLeaveCorrectionConfiguration : IEntityTypeConfiguration<StatutoryLeaveCorrection>
{
    public void Configure(EntityTypeBuilder<StatutoryLeaveCorrection> builder)
    {
        builder.Property(c => c.Reason).HasMaxLength(500);
        builder.HasOne(c => c.Lot).WithMany(l => l.Corrections).HasForeignKey(c => c.LotId)
               .OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint("CK_StatutoryLeaveCorrections_Days", "\"Days\" > 0"));
    }
}