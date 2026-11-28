using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Statutory.LabourWelfareFund;

public class GetLwfRequest
{
    public Guid Id { get; set; }
}

public class GetLwfEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetLwfRequest, LwfResponse>
{
    public override void Configure()
    {
        Get("lwf/{id}");
        Group<StatutoryGroup>();
        Definition.AnyPermission(AppPermissions.PayrollRead, AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(GetLwfRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var config = await dbContext.LabourWelfareFundConfigurations
                                    .AsNoTracking()
                                    .Where(l => l.Id == req.Id && l.OrganizationId == organizationId)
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
                                    .FirstOrDefaultAsync(ct);

        if (config == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(config, ct);
    }
}