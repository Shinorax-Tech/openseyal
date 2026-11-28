using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Statutory;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Statutory.LabourWelfareFund;

public class UpdateLwfEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<UpdateLwfRequest, LwfResponse, UpdateLwfMapper>
{
    public override void Configure()
    {
        Patch("lwf/{id}");
        Group<StatutoryGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(UpdateLwfRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var config = await dbContext.LabourWelfareFundConfigurations
                                    .FirstOrDefaultAsync(l => l.Id == req.Id && l.OrganizationId == organizationId, ct);

        if (config == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion<LabourWelfareFundConfiguration>(config, req.IfMatch);

        if (!string.Equals(config.State, req.State, StringComparison.CurrentCultureIgnoreCase))
        {
            var stateExists = await dbContext.LabourWelfareFundConfigurations
                                             .AnyAsync(
                                                 l => l.OrganizationId == organizationId &&
                                                      l.Id != req.Id &&
                                                      l.State.ToLower() == req.State.ToLower(),
                                                 ct);

            if (stateExists)
            {
                AddError(r => r.State, "A Labour Welfare Fund configuration already exists for this state.");
                ThrowIfAnyErrors(409);
            }
        }

        Map.UpdateEntity(req, config);

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(config);
        await Send.OkAsync(response, ct);
    }
}

public sealed class UpdateLwfMapper : Mapper<UpdateLwfRequest, LwfResponse, LabourWelfareFundConfiguration>
{
    public override LabourWelfareFundConfiguration UpdateEntity(UpdateLwfRequest r,
                                                                LabourWelfareFundConfiguration config)
    {
        config.State = r.State;
        config.StateCode = r.StateCode;
        config.EmployeeContributionAmount = r.EmployeeContributionAmount;
        config.EmployerContributionAmount = r.EmployerContributionAmount;
        config.DeductionCycle = r.DeductionCycle;
        config.Status = r.Status;

        return config;
    }

    public override LwfResponse FromEntity(LabourWelfareFundConfiguration e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            State = e.State,
            StateCode = e.StateCode,
            EmployeeContributionAmount = e.EmployeeContributionAmount,
            EmployerContributionAmount = e.EmployerContributionAmount,
            DeductionCycle = e.DeductionCycle,
            Status = e.Status,
            ConcurrencyToken = e.xmin.ToString()
        };
}