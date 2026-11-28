using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Seyal.Domain.Entities;

namespace Seyal.Data.Configurations;

public class ShiftConfiguration : IEntityTypeConfiguration<Shift>
{
    public void Configure(EntityTypeBuilder<Shift> builder)
    {
        builder.Property(s => s.WorkingPeriods).HasColumnType("jsonb")
               .HasConversion(new JsonValueConverter<List<ShiftWorkingPeriod>>())
               .Metadata.SetValueComparer(new JsonValueComparer<List<ShiftWorkingPeriod>>());
        builder.Property(s => s.ScheduleVersions).HasColumnType("jsonb")
               .HasConversion(new JsonValueConverter<List<ShiftScheduleVersion>>())
               .Metadata.SetValueComparer(new JsonValueComparer<List<ShiftScheduleVersion>>());
    }
}

public class TimeSheetConfiguration : IEntityTypeConfiguration<TimeSheet>
{
    public void Configure(EntityTypeBuilder<TimeSheet> builder)
    {
        builder.Property(t => t.Status).HasConversion<string>();

        builder.HasIndex(t => new { t.OrganizationId, t.EmployeeId, t.Date }).IsUnique();
        builder.HasIndex(t => new { t.EmployeeId, t.Date });
        builder.HasIndex(t => new { t.OrganizationId, t.Date });
    }
}

public class AttendanceSessionConfiguration : IEntityTypeConfiguration<AttendanceSession>
{
    public void Configure(EntityTypeBuilder<AttendanceSession> builder)
    {
        builder.HasIndex(a => new { a.OrganizationId, a.EmployeeId, a.CheckIn });
        builder.HasIndex(a => new { a.OrganizationId, a.EmployeeId, a.Date });

        builder.Property(a => a.RoutePings)
               .HasColumnType("jsonb")
               .HasConversion(new JsonValueConverter<List<RoutePingRecord>>())
               .Metadata.SetValueComparer(new JsonValueComparer<List<RoutePingRecord>>());
    }
}

public class AttendancePolicyConfiguration : IEntityTypeConfiguration<AttendancePolicy>
{
    public void Configure(EntityTypeBuilder<AttendancePolicy> builder)
    {
        builder.Property(a => a.TrackingMode).HasConversion<string>();

        builder.HasIndex(a => new { a.OrganizationId, a.BranchId })
               .IsUnique().AreNullsDistinct(false)
               .HasFilter("\"DeletedAt\" IS NULL");
        builder.HasIndex(a => a.OrganizationId);
    }
}

public class WorkWeekProfileConfiguration : IEntityTypeConfiguration<WorkWeekProfile>
{
    public void Configure(EntityTypeBuilder<WorkWeekProfile> builder)
    {
        builder.HasIndex(w => new { w.OrganizationId, w.Name }).IsUnique();
    }
}

public class PublicHolidayConfiguration : IEntityTypeConfiguration<PublicHoliday>
{
    public void Configure(EntityTypeBuilder<PublicHoliday> builder)
    {
        builder.Property(p => p.Type).HasConversion<string>();

        builder.HasIndex(h => new { h.OrganizationId, h.Date, h.Name }).IsUnique();
        builder.HasIndex(h => new { h.OrganizationId, h.Date });
        builder.HasIndex(h => h.BranchId);
    }
}

public class PayDeductionConfiguration : IEntityTypeConfiguration<PayDeduction>
{
    public void Configure(EntityTypeBuilder<PayDeduction> builder)
    {
        builder.HasIndex(l => new { l.OrganizationId, l.EmployeeId, l.Date });

        builder.HasOne(l => l.RevokedBy)
               .WithMany()
               .HasForeignKey(l => l.RevokedById)
               .OnDelete(DeleteBehavior.Restrict);
    }
}

public class OvertimePolicyConfiguration : IEntityTypeConfiguration<OvertimePolicy>
{
    public void Configure(EntityTypeBuilder<OvertimePolicy> builder)
    {
        builder.Property(o => o.CompensationType).HasConversion<string>();

        builder.HasIndex(o => new { o.OrganizationId, o.BranchId })
               .IsUnique().AreNullsDistinct(false)
               .HasFilter("\"DeletedAt\" IS NULL");
        builder.HasIndex(o => o.OrganizationId);
    }
}

public class DailyProductivityLogConfiguration : IEntityTypeConfiguration<DailyProductivityLog>
{
    public void Configure(EntityTypeBuilder<DailyProductivityLog> builder)
    {
        builder.HasIndex(d => new { d.OrganizationId, d.EmployeeId, d.Date }).IsUnique();

        builder.Property(d => d.AppUsage)
               .HasColumnType("jsonb")
               .HasConversion(new JsonValueConverter<Dictionary<string, int>>())
               .Metadata.SetValueComparer(new JsonValueComparer<Dictionary<string, int>>());

        builder.Property(d => d.IdlePeriods)
               .HasColumnType("jsonb")
               .HasConversion(new JsonValueConverter<List<IdlePeriodRecord>>())
               .Metadata.SetValueComparer(new JsonValueComparer<List<IdlePeriodRecord>>());

        builder.HasOne(d => d.Employee)
               .WithMany()
               .HasForeignKey(d => d.EmployeeId)
               .OnDelete(DeleteBehavior.Restrict);
    }
}

public class AttendanceRegularizationRequestConfiguration : IEntityTypeConfiguration<AttendanceRegularizationRequest>
{
    public void Configure(EntityTypeBuilder<AttendanceRegularizationRequest> b)
    {
        b.Property(r => r.Status).HasConversion<string>();
        b.Property(r => r.ReasonType).HasConversion<string>();
        b.Property(r => r.Reason).HasMaxLength(2000);
        b.Property(r => r.RejectedReason).HasMaxLength(2000);
        b.HasIndex(r => new { r.OrganizationId, r.EmployeeId, r.Date });
        b.HasIndex(r => new { r.OrganizationId, r.Status });
        b.HasOne(r => r.Employee).WithMany().HasForeignKey(r => r.EmployeeId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(r => r.Session).WithMany().HasForeignKey(r => r.SessionId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<AttendanceSession>().WithMany().HasForeignKey(r => new { r.ResultingSessionId, r.OrganizationId })
         .HasPrincipalKey(s => new { s.Id, s.OrganizationId }).OnDelete(DeleteBehavior.Restrict);
        b.HasOne<Organization>().WithMany().HasForeignKey(r => r.OrganizationId).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(r => r.ApprovedBy).WithMany().HasForeignKey(r => r.ApprovedById).OnDelete(DeleteBehavior.Restrict);
        b.HasOne(r => r.RejectedBy).WithMany().HasForeignKey(r => r.RejectedById).OnDelete(DeleteBehavior.Restrict);
        b.ToTable(t => t.HasCheckConstraint(
            "CK_Regularization_CheckOut",
            "\"CheckOut\" IS NULL OR \"CheckOut\" > \"CheckIn\""));
    }
}