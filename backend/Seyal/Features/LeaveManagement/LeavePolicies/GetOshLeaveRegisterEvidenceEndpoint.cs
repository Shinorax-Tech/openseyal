using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Current ledger and paid settlement evidence for preparing a register page.</summary>
public sealed record OshLeaveRegisterEvidence(DateOnly EnteredService,
                                              IReadOnlyList<DateOnly> LeaveDueDates,
                                              IReadOnlyList<DateOnly> LeaveAllowedDates,
                                              IReadOnlyList<OshLeaveRegisterPaidAmount> PaidInLieu,
                                              decimal CurrentRefusedCarryDays,
                                              decimal CurrentUnpaidYearEndExcessDays);

public sealed record OshLeaveRegisterPaidAmount(DateOnly PayDate, decimal Amount);

public sealed class GetOshLeaveRegisterEvidenceEndpoint(AppDbContext db,
                                                        ICurrentUserService user,
                                                        OshLeaveRegisterScope registerScope)
    : Endpoint<GetOshLeaveRegisterRequest, OshLeaveRegisterEvidence>
{
    public override void Configure()
    {
        Get("earned-coverage/form-xx/{employeeId}/{year}/evidence");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
    }

    public override async Task HandleAsync(GetOshLeaveRegisterRequest req, CancellationToken ct)
    {
        user.EnsureScope(AppPermissions.LeavesManage, null);
        var owner = await registerScope.ResolveAsync(
                        user.OrganizationId!.Value,
                        req.EmployeeId,
                        req.Year,
                        req.BranchId,
                        ct);
        var start = new DateOnly(req.Year, 1, 1);
        var end = new DateOnly(req.Year, 12, 31);
        var due = await db.StatutoryLeaveLots.Where(l => l.EmployeeId == req.EmployeeId &&
                                                         (l.SourceRegime ?? l.Coverage.Regime) ==
                                                         EarnedLeaveRegime.OshCode &&
                                                         l.AvailableFrom >= start &&
                                                         l.AvailableFrom <= end &&
                                                         l.GrantedDays > 0m).Select(l => l.AvailableFrom)
                          .Distinct().OrderBy(date => date).ToListAsync(ct);
        var taken = await db.RequestDayAllocations.Where(a => a.EmployeeId == req.EmployeeId &&
                                                              a.BranchId == owner.BranchId &&
                                                              a.Date >= start &&
                                                              a.Date <= end &&
                                                              a.Days > 0m &&
                                                              a.LeaveRequest != null &&
                                                              a.LeaveRequest.Type == LeaveType.Earned &&
                                                              a.LeaveRequest.Status == RequestStatus.Approved)
                            .Select(a => a.Date).Distinct().OrderBy(date => date)
                            .ToListAsync(ct);
        var paid = await db.StatutoryLeaveCashouts.Where(q => q.EmployeeId == req.EmployeeId &&
                                                              q.BranchId == owner.BranchId &&
                                                              (q.SourceRegime ?? q.Coverage.Regime) ==
                                                              EarnedLeaveRegime.OshCode &&
                                                              q.AsOf >= start &&
                                                              q.AsOf <= end &&
                                                              q.PaySlip != null &&
                                                              q.PaySlip.PayrollRun != null &&
                                                              q.PaySlip.PayrollRun.Status == PayrollRunStatus.Paid &&
                                                              q.State == StatutoryLeaveCashoutState.Consumed)
                           .Select(q => new OshLeaveRegisterPaidAmount(q.PaySlip!.PayrollRun!.PayDate, q.PayoutAmount))
                           .OrderBy(q => q.PayDate).ToListAsync(ct);
        var lots = await db.StatutoryLeaveLots.Where(l => l.EmployeeId == req.EmployeeId &&
                                                          (l.SourceRegime ?? l.Coverage.Regime) ==
                                                          EarnedLeaveRegime.OshCode &&
                                                          l.PeriodStart <= end)
                           .GroupBy(l => l.EmployeeId).Select(g => new
                           {
                               Protected = g.Sum(l => l.ProtectedRefusal ? l.RemainingDays : 0m),
                               Payable = g.Sum(l => l.PayableDays)
                           }).SingleOrDefaultAsync(ct);
        await Send.OkAsync(new(owner.JoinedAt, due, taken, paid, lots?.Protected ?? 0m, lots?.Payable ?? 0m), ct);
    }
}