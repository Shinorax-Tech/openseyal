using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Runs;

public class GetPayrollRunRequest
{
    public Guid Id { get; set; }
}

public class GetPayrollRunEndpoint(AppDbContext dbContext,
                                   ICurrentUserService currentUser)
    : Endpoint<GetPayrollRunRequest, PayrollRunResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<PayrollRunGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage, AppPermissions.PayrollRun);
    }

    public override async Task HandleAsync(GetPayrollRunRequest req, CancellationToken ct)
    {
        var run = await dbContext.PayrollRuns.AuthorizeAnyScope(
                                     currentUser,
                                     [
                                         AppPermissions.PayrollRead, AppPermissions.PayrollManage,
                                         AppPermissions.PayrollRun
                                     ])
                                 .AsNoTracking()
                                 .Where(r => r.Id == req.Id)
                                 .Select(r => new PayrollRunResponse
                                 {
                                     DeletedAt = r.DeletedAt,
                                     Id = r.Id,
                                     BranchId = r.BranchId,
                                     Currency = dbContext.Branches.Where(b => b.Id == r.BranchId)
                                                         .Select(b => b.Currency).FirstOrDefault() ??
                                                CurrencyCode.XXX,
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
                                 .FirstOrDefaultAsync(ct);

        if (run == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(run, ct);
    }
}