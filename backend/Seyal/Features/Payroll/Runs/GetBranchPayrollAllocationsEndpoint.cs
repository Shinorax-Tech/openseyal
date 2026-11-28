using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Runs;

public class BranchPayrollAllocationQuery : GridifyQuery
{
    [QueryParam]
    public Guid? PayrollRunId { get; set; }
}

public class BranchPayrollAllocationResponse
{
    public Guid Id { get; set; }
    public Guid? PayrollRunId { get; set; }
    public CurrencyCode Currency { get; set; } = CurrencyCode.XXX;
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public DateOnly SegmentStart { get; set; }
    public DateOnly SegmentEnd { get; set; }
    public string ComponentName { get; set; } = string.Empty;
    public PayslipLineItemType ComponentType { get; set; }
    public decimal Amount { get; set; }
}

public class GetBranchPayrollAllocationsEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<BranchPayrollAllocationQuery, Paging<BranchPayrollAllocationResponse>>
{
    public override void Configure()
    {
        Get("allocations");
        Group<PayrollRunGroup>();
        Policies(AppPermissions.PayrollRead);
        ClaimsAll("organization_id", "seyal_user_id");
    }

    public override async Task HandleAsync(BranchPayrollAllocationQuery req, CancellationToken ct)
    {
        var result = await db.PayslipBranchAllocations.AsNoTracking().AuthorizeScope(user, AppPermissions.PayrollRead)
                             .Where(a => a.PaySlip.Status != PayslipStatus.Cancelled &&
                                         (req.PayrollRunId == null || a.PaySlip.PayrollRunId == req.PayrollRunId))
                             .Select(a => new BranchPayrollAllocationResponse
                             {
                                 Id = a.Id, BranchId = a.BranchId, BranchName = a.BranchName, EmployeeId = a.EmployeeId,
                                 PayrollRunId = a.PaySlip.PayrollRunId,
                                 Currency = db.Branches.Where(b
                                                  => b.Id == a.PaySlip.BranchId && b.OrganizationId == a.OrganizationId)
                                              .Select(b => b.Currency).FirstOrDefault() ??
                                            CurrencyCode.XXX,
                                 EmployeeCode = a.PaySlip.Employee.EmployeeCode,
                                 EmployeeName = a.PaySlip.Employee.User.FirstName +
                                                " " +
                                                a.PaySlip.Employee.User.LastName,
                                 SegmentStart = a.SegmentStart,
                                 SegmentEnd = a.SegmentEnd,
                                 ComponentName = a.LineItem.ComponentName, ComponentType = a.LineItem.ComponentType,
                                 Amount = a.Amount
                             }).GridifyAsync(req, ct);
        await Send.OkAsync(result, ct);
    }
}