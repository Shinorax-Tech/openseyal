using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Runs;

public class GetPayrollRunsRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetPayrollRunsEndpoint(AppDbContext dbContext,
                                    ICurrentUserService currentUser)
    : Endpoint<GetPayrollRunsRequest, Paging<PayrollRunResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<PayrollRunGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage, AppPermissions.PayrollRun);
    }

    public override async Task HandleAsync(GetPayrollRunsRequest req, CancellationToken ct)
    {
        var query = dbContext.PayrollRuns.AuthorizeAnyScope(
            currentUser,
            [AppPermissions.PayrollRead, AppPermissions.PayrollManage, AppPermissions.PayrollRun]).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query
                           .Select(r => new PayrollRunResponse
                           {
                               DeletedAt = r.DeletedAt,
                               Id = r.Id,
                               BranchId = r.BranchId,
                               Currency = r.Branch.Currency ?? CurrencyCode.XXX,
                               BranchName = r.Branch.Name,
                               PayPeriodStart = r.PayPeriodStart,
                               PayPeriodEnd = r.PayPeriodEnd,
                               Status = r.Status,
                               TotalEmployeesProcessed = r.PaySlips.Count,
                               TotalGrossPay = r.PaySlips.Sum(p => p.GrossPay),
                               TotalDeductions = r.PaySlips.Sum(p => p.TotalDeductions),
                               TotalNetPay = r.PaySlips.Sum(p => p.NetPay),
                               CreatedAt = r.CreatedAt,
                               PayScheduleId = r.PayScheduleId,
                               ConcurrencyToken = r.xmin.ToString()
                           })
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}