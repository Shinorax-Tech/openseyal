using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Entities.Statutory;

namespace Seyal.Data.Configurations;

public class EarningComponentConfiguration : IEntityTypeConfiguration<EarningComponent>
{
    public void Configure(EntityTypeBuilder<EarningComponent> builder)
    {
        builder.Property(e => e.EarningType).HasConversion<string>();
        builder.Property(e => e.ValueType).HasConversion<string>();
        builder.Property(e => e.EpfInclusionType).HasConversion<string>();
        builder.Property(e => e.Status).HasConversion<string>();
        builder.Property(e => e.FormulaBasedOn).HasColumnType("text[]");
        builder.HasIndex(e => new { e.OrganizationId, e.DisplayName }).IsUnique();
    }
}

public class SalaryRevisionConfiguration : IEntityTypeConfiguration<SalaryRevision>
{
    public void Configure(EntityTypeBuilder<SalaryRevision> builder)
    {
        builder.Property(r => r.RevisionStatus).HasConversion<string>();
        builder.Property(r => r.Components).HasColumnType("jsonb")
               .HasConversion(new JsonValueConverter<List<SalaryRevisionComponentSnapshot>>())
               .Metadata.SetValueComparer(new JsonValueComparer<List<SalaryRevisionComponentSnapshot>>());
        builder.HasIndex(r => new { r.OrganizationId, r.EmployeeId });
    }
}

public class EmployeeFbpDeclarationConfiguration : IEntityTypeConfiguration<EmployeeFbpDeclaration>
{
    public void Configure(EntityTypeBuilder<EmployeeFbpDeclaration> builder)
    {
        builder.Property(f => f.RejectionReason).HasMaxLength(EmployeeFbpDeclaration.MaxRejectionReasonLength);
        builder.Property(f => f.Status).HasConversion<string>();
        builder.Property(f => f.Allocations).HasColumnType("jsonb")
               .HasConversion(new JsonValueConverter<List<FbpAllocationSnapshot>>())
               .Metadata.SetValueComparer(new JsonValueComparer<List<FbpAllocationSnapshot>>());
        builder.ComplexProperty(f => f.FiscalPeriod);
    }
}

public class ProfessionalTaxConfigurationConfiguration : IEntityTypeConfiguration<ProfessionalTaxConfiguration>
{
    public void Configure(EntityTypeBuilder<ProfessionalTaxConfiguration> builder)
    {
        builder.Property(p => p.TaxConfigurationFrequency).HasConversion<string>();
        builder.Property(p => p.GrossSalaryConfigurationFrequency).HasConversion<string>();
        builder.HasIndex(p => new { p.OrganizationId, p.State }).IsUnique();
    }
}

public class ProfessionalTaxSlabConfiguration : IEntityTypeConfiguration<ProfessionalTaxSlab>
{
    public void Configure(EntityTypeBuilder<ProfessionalTaxSlab> builder)
    {
        builder.Property(s => s.DeductionMonths).HasColumnType("text[]");
    }
}

public class InvestmentDeclarationConfiguration : IEntityTypeConfiguration<InvestmentDeclaration>
{
    public void Configure(EntityTypeBuilder<InvestmentDeclaration> builder)
    {
        builder.Property(i => i.TaxRegime).HasConversion<string>();
        builder.Property(i => i.Status).HasConversion<string>();
        builder.Property(i => i.ReturnReason).HasMaxLength(InvestmentDeclaration.MaxReturnReasonLength);
        builder.ComplexProperty(i => i.FiscalPeriod);

        builder.HasOne(i => i.ReviewedBy)
               .WithMany(e => e.ReviewedInvestmentDeclarations)
               .HasForeignKey(i => i.ReviewedById)
               .OnDelete(DeleteBehavior.Restrict);
    }
}

public class InvestmentDeclarationItemConfiguration : IEntityTypeConfiguration<InvestmentDeclarationItem>
{
    public void Configure(EntityTypeBuilder<InvestmentDeclarationItem> builder)
    {
        builder.Property(i => i.SectionCategory).HasConversion<string>();
        builder.Property(i => i.InvestmentType).HasConversion<string>();

        builder.Property(i => i.AdditionalDetails)
               .HasColumnType("jsonb")
               .HasConversion(new JsonValueConverter<Dictionary<string, string>>())
               .Metadata.SetValueComparer(new JsonValueComparer<Dictionary<string, string>>());
    }
}

public class SalaryEarningConfiguration : IEntityTypeConfiguration<SalaryEarning>
{
    public void Configure(EntityTypeBuilder<SalaryEarning> builder)
    {
        builder.Property(e => e.CalculationType).HasConversion<string>();
        builder.HasIndex(e => new { e.SalaryId, e.EarningComponentId }).IsUnique();
    }
}

public class ReimbursementComponentConfiguration : IEntityTypeConfiguration<ReimbursementComponent>
{
    public void Configure(EntityTypeBuilder<ReimbursementComponent> builder)
    {
        builder.Property(r => r.ReimbursementType).HasConversion<string>();
        builder.Property(r => r.CarryForwardOption).HasConversion<string>();
        builder.Property(r => r.Status).HasConversion<string>();
        builder.HasIndex(r => new { r.OrganizationId, r.DisplayName }).IsUnique();
    }
}

public class BenefitComponentConfiguration : IEntityTypeConfiguration<BenefitComponent>
{
    public void Configure(EntityTypeBuilder<BenefitComponent> builder)
    {
        builder.Property(b => b.BenefitPlan).HasConversion<string>();
        builder.Property(b => b.BenefitCategory).HasConversion<string>();
        builder.Property(b => b.TaxExemptionSubType).HasConversion<string>();
        builder.Property(b => b.TaxExemptSection).HasConversion<string>();
        builder.Property(b => b.Status).HasConversion<string>();
        builder.HasIndex(b => new { b.OrganizationId, b.BenefitName }).IsUnique();
    }
}

public class DeductionComponentConfiguration : IEntityTypeConfiguration<DeductionComponent>
{
    public void Configure(EntityTypeBuilder<DeductionComponent> builder)
    {
        builder.Property(d => d.DeductionType).HasConversion<string>();
        builder.Property(d => d.Status).HasConversion<string>();
        builder.HasIndex(d => new { d.OrganizationId, d.DeductionName }).IsUnique();
    }
}

public class SalaryDeductionConfiguration : IEntityTypeConfiguration<SalaryDeduction>
{
    public void Configure(EntityTypeBuilder<SalaryDeduction> builder)
    {
        builder.HasIndex(d => new { d.SalaryId, d.DeductionComponentId }).IsUnique();
    }
}

public class ReimbursementClaimConfiguration : IEntityTypeConfiguration<ReimbursementClaim>
{
    public void Configure(EntityTypeBuilder<ReimbursementClaim> builder)
    {
        builder.HasOne(c => c.Employee).WithMany(e => e.ReimbursementClaims).HasForeignKey(c => c.EmployeeId)
               .OnDelete(DeleteBehavior.Restrict);
        builder.HasOne(c => c.ReservationBalance).WithMany()
               .HasForeignKey(c => new { c.ReservationBalanceId, c.OrganizationId })
               .HasPrincipalKey(b => new { b.Id, b.OrganizationId }).OnDelete(DeleteBehavior.Restrict);
        builder.ToTable(t => t.HasCheckConstraint(
            "CK_ReimbursementClaim_Reservation",
            "\"ReservedAmount\" >= 0 AND (\"ReservedAmount\" = 0 OR \"ReservationBalanceId\" IS NOT NULL)"));
        builder.Property(r => r.RejectedReason).HasMaxLength(2000);
        builder.Property(r => r.Status).HasConversion<string>();
        builder.HasIndex(r => new { r.OrganizationId, r.ClaimNumber }).IsUnique();
        builder.HasOne(r => r.ProofFile).WithMany().HasForeignKey(r => r.ProofFileId).OnDelete(DeleteBehavior.SetNull);
    }
}

// Statutory Config Mappings
public class EpfConfigurationConfiguration : IEntityTypeConfiguration<EpfConfiguration>
{
    public void Configure(EntityTypeBuilder<EpfConfiguration> builder)
    {
        builder.Property(e => e.DeductionCycle).HasConversion<string>();
        builder.HasIndex(e => e.OrganizationId).IsUnique();
    }
}

public class EsiConfigurationConfiguration : IEntityTypeConfiguration<EsiConfiguration>
{
    public void Configure(EntityTypeBuilder<EsiConfiguration> builder)
    {
        builder.Property(e => e.DeductionCycle).HasConversion<string>();
        builder.HasIndex(e => e.OrganizationId).IsUnique();
    }
}

public class LabourWelfareFundConfigurationConfiguration : IEntityTypeConfiguration<LabourWelfareFundConfiguration>
{
    public void Configure(EntityTypeBuilder<LabourWelfareFundConfiguration> builder)
    {
        builder.Property(l => l.DeductionCycle).HasConversion<string>();
        builder.Property(l => l.Status).HasConversion<string>();
        builder.HasIndex(l => new { l.OrganizationId, l.State }).IsUnique();
    }
}

public class OrganisationTaxDetailConfiguration : IEntityTypeConfiguration<OrganisationTaxDetail>
{
    public void Configure(EntityTypeBuilder<OrganisationTaxDetail> builder)
    {
        builder.Property(o => o.TaxPaymentFrequency).HasConversion<string>();
        builder.Property(o => o.DeductorType).HasConversion<string>();
        builder.HasIndex(o => o.OrganizationId).IsUnique();
    }
}

public class PayScheduleConfiguration : IEntityTypeConfiguration<PaySchedule>
{
    public void Configure(EntityTypeBuilder<PaySchedule> builder)
    {
        builder.Property(p => p.PayScheduleType).HasConversion<string>();
        builder.Property(p => p.PayDay).HasConversion<string>();
        builder.Property(p => p.WorkingDaysCalculationType).HasConversion<string>();
        builder.Property(p => p.MidMonthJoinBehavior).HasConversion<string>();
        builder.HasIndex(p => p.OrganizationId);
    }
}

public class ReimbursementBalanceConfiguration : IEntityTypeConfiguration<ReimbursementBalance>
{
    public void Configure(EntityTypeBuilder<ReimbursementBalance> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint("CK_ReimbursementBalance_PendingAmount", "\"PendingAmount\" >= 0"));
        builder.ComplexProperty(r => r.FiscalPeriod);
    }
}