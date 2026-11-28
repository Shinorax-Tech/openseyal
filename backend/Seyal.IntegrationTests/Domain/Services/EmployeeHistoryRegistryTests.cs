using Seyal.Data;
using Seyal.Domain.Common;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services;

public class EmployeeHistoryRegistryTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData("TimeSheet"), InlineData("AttendanceSession"), InlineData("DailyProductivityLog"),
     InlineData("PayDeduction"), InlineData("Salary"), InlineData("PayrollAdjustment"),
     InlineData("ReimbursementClaim"), InlineData("RequestDayAllocation"), InlineData("PaySlip"),
     InlineData("PayslipBranchAllocation"), InlineData("AttendanceRegularizationRequest"), InlineData("SalaryRevision"),
     InlineData("ResignationRequest"), InlineData("EmployeeSeparation"), InlineData("LeaveRequest"),
     InlineData("WfhRequest"), InlineData("LeaveTransaction")]
    public async Task History_UsesBusinessDateAndFiltersByEmployee(string kind)
    {
        await ExecuteDbContextAsync(async db =>
        {
            var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-5);
            var record = Record(kind, date);
            db.Add(record);
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);

            EmployeeHistoryRegistry.RegisteredTypes(db).ShouldContain(record.GetType());
            (await EmployeeHistoryRegistry.HasRecordsBeforeAsync(db, DefaultEmployeeId, date)).ShouldBeFalse();
            (await EmployeeHistoryRegistry.HasRecordsBeforeAsync(db, DefaultEmployeeId, date.AddDays(1)))
                .ShouldBeTrue();
            (await EmployeeHistoryRegistry.HasRecordsBeforeAsync(db, Guid.NewGuid(), date.AddDays(1))).ShouldBeFalse();
        });
    }

    [Fact]
    public async Task ArchivedHistory_StillPreventsCorrection()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var date = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(-5);
            db.PayDeductions.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    Date = date, DeletedAt = DateTime.UtcNow
                });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            (await EmployeeHistoryRegistry.HasRecordsBeforeAsync(db, DefaultEmployeeId, date.AddDays(1)))
                .ShouldBeTrue();
        });
    }

    [Fact]
    public async Task UndatedLedger_DoesNotInventAHistoricalDate()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.LeaveTransactions.Add(new() { OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId });
            await db.SaveChangesAsync(TestContext.Current.CancellationToken);
            (await EmployeeHistoryRegistry.HasRecordsBeforeAsync(db, DefaultEmployeeId, DateOnly.MaxValue))
                .ShouldBeFalse();
        });
    }

    private IEmployeeDatedRecord Record(string kind, DateOnly date)
    {
        IEmployeeDatedRecord record = kind switch
        {
            "TimeSheet" => new TimeSheet { Date = date },
            "AttendanceSession" => new AttendanceSession
            {
                Date = date, CheckIn = date.ToDateTime(new(9, 0), DateTimeKind.Utc),
                CheckOut = date.ToDateTime(new(17, 0), DateTimeKind.Utc)
            },
            "DailyProductivityLog" => new DailyProductivityLog { Date = date },
            "PayDeduction" => new PayDeduction { Date = date },
            "Salary" => Salary(date),
            "PayrollAdjustment" => new PayrollAdjustment
                { AttributionDate = date, PayPeriodStart = date, PayPeriodEnd = date },
            "ReimbursementClaim" => new ReimbursementClaim
            {
                ClaimDate = date, Status = RequestStatus.Rejected,
                ReimbursementComponent = new() { OrganizationId = DefaultOrganizationId, DisplayName = "History" }
            },
            "RequestDayAllocation" => new RequestDayAllocation { Date = date, LeaveRequest = Leave(date) },
            "PaySlip" => Slip(date),
            "PayslipBranchAllocation" => Allocation(date),
            "AttendanceRegularizationRequest" => new AttendanceRegularizationRequest
            {
                Date = date, CheckIn = date.ToDateTime(new(9, 0), DateTimeKind.Utc),
                CheckOut = date.ToDateTime(new(17, 0), DateTimeKind.Utc), Status = RequestStatus.Cancelled
            },
            "SalaryRevision" => new SalaryRevision { EffectiveFrom = date, PayoutMonth = date },
            "ResignationRequest" => new ResignationRequest
                { NoticeDate = date, RequestedLastWorkingDay = date, Status = ResignationStatus.Rejected },
            "EmployeeSeparation" => new EmployeeSeparation { LastWorkingDay = date },
            "LeaveRequest" => Leave(date),
            "WfhRequest" => new WfhRequest { StartDate = date, EndDate = date, Status = RequestStatus.Rejected },
            "LeaveTransaction" => new LeaveTransaction { AttributionDate = date },
            _ => throw new ArgumentOutOfRangeException(nameof(kind))
        };
        var owned = (IHistoricalOrgStamped)record;
        owned.OrganizationId = DefaultOrganizationId;

        // Public concrete setters are used by all transaction entities.
        record.GetType().GetProperty(nameof(IEmployeeDatedRecord.EmployeeId))!.SetValue(record, DefaultEmployeeId);

        return record;
    }

    private Salary Salary(DateOnly date)
        => new() { OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, EffectiveFrom = date };

    private LeaveRequest Leave(DateOnly date)
        => new()
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
            StartDate = date, EndDate = date, Type = LeaveType.Unpaid, Status = RequestStatus.Rejected
        };

    private PaySlip Slip(DateOnly date)
        => new()
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
            PayPeriodStart = date, PayPeriodEnd = date, Salary = Salary(date)
        };

    private PayslipBranchAllocation Allocation(DateOnly date)
    {
        var slip = Slip(date);
        var line = new PaySlipLineItem
            { OrganizationId = DefaultOrganizationId, PaySlip = slip, ComponentName = "History" };
        slip.LineItems.Add(line);

        return new() { PaySlip = slip, LineItem = line, SegmentStart = date, SegmentEnd = date };
    }
}