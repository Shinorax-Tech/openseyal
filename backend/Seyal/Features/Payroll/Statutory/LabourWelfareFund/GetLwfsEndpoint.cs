using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Statutory.LabourWelfareFund;

public class GetLwfsRequest : GridifyQuery { }

public class GetLwfsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetLwfsRequest, Paging<LwfResponse>>
{
    public override void Configure()
    {
        Get("lwf");
        Group<StatutoryGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(GetLwfsRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var query = dbContext.LabourWelfareFundConfigurations
                             .AsNoTracking()
                             .Where(l => l.OrganizationId == organizationId);

        var result = await query
                           .Select(l => new LwfResponse
                           {
                               DeletedAt = l.DeletedAt,
                               Id = l.Id,
                               State = l.State,
                               StateCode = l.StateCode,
                               EmployeeContributionAmount = l.EmployeeContributionAmount,
                               EmployerContributionAmount = l.EmployerContributionAmount,
                               DeductionCycle = l.DeductionCycle,
                               Status = l.Status,
                               ConcurrencyToken = l.xmin.ToString()
                           })
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}