using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities.Leave;

namespace Seyal.Data.Configurations;

public sealed class StatutoryLeaveLotConfiguration : IEntityTypeConfiguration<StatutoryLeaveLot>
{
    public void Configure(EntityTypeBuilder<StatutoryLeaveLot> builder)
    {
        builder.HasIndex(l => new { l.OrganizationId, l.EmployeeId, l.PeriodStart });
        builder.HasIndex(l => new { l.OrganizationId, l.SharedFromLotId, l.AssessmentThrough }).IsUnique()
               .HasFilter("\"SharedFromLotId\" IS NOT NULL");
        builder.HasOne(l => l.SharedFromLot).WithMany().HasForeignKey(l => l.SharedFromLotId)
               .OnDelete(DeleteBehavior.Restrict);
        builder.Property(l => l.ReviewReference).HasMaxLength(200);
        builder.Property(l => l.SourceRegime).HasConversion<string>();
        builder.Property(l => l.CalculationJson).HasColumnType("jsonb");
        builder.HasOne(l => l.Employee).WithMany().HasForeignKey(l => l.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(l => l.Coverage).WithMany().HasForeignKey(l => l.CoverageId).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint(
            "CK_StatutoryLeaveLots_Days",
            "\"GrantedDays\" >= 0 AND \"WithheldAtAccumulationLimit\" >= 0 AND " +
            "\"RemainingDays\" >= \"ReservedDays\" AND \"ReservedDays\" >= 0 AND \"PayableDays\" >= \"PayableReservedDays\" AND \"PayableReservedDays\" >= 0"));
        builder.ToTable(t => t.HasCheckConstraint(
            "CK_StatutoryLeaveLots_Shared",
            "\"SharedTamilNaduCreditedDays\" >= 0 AND \"SharedTransferredDays\" >= 0 AND " +
            "(\"SharedTamilNaduPeriodStart\" IS NOT NULL OR " +
            "(\"SharedTamilNaduCreditedDays\" = 0 AND \"SharedTransferredDays\" = 0))"));
    }
}

public sealed class StatutoryLeaveAllocationConfiguration : IEntityTypeConfiguration<StatutoryLeaveAllocation>
{
    public void Configure(EntityTypeBuilder<StatutoryLeaveAllocation> builder)
    {
        builder.Property(a => a.State).HasConversion<string>();
        builder.HasIndex(a => new { a.OrganizationId, a.RequestId, a.LotId, a.Date }).IsUnique();
        builder.HasOne(a => a.Lot).WithMany().HasForeignKey(a => a.LotId).OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(a => a.Request).WithMany().HasForeignKey(a => a.RequestId).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint(
            "CK_StatutoryLeaveAllocations_Days",
            "\"Days\" > 0 AND \"PayableOnReleaseDays\" >= 0 AND \"PayableOnReleaseDays\" <= \"Days\""));
    }
}