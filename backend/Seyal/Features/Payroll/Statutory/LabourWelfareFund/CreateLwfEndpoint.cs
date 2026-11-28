using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Statutory;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Statutory.LabourWelfareFund;

public class CreateLwfEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<CreateLwfRequest, LwfResponse, CreateLwfMapper>
{
    public override void Configure()
    {
        Post("lwf");
        Group<StatutoryGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(CreateLwfRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var stateExists = await dbContext.LabourWelfareFundConfigurations
                                         .AnyAsync(
                                             l => l.OrganizationId == organizationId &&
                                                  l.State.ToLower() == req.State.ToLower(),
                                             ct);

        if (stateExists)
        {
            AddError(r => r.State, "A Labour Welfare Fund configuration already exists for this state.");
            ThrowIfAnyErrors(409);
        }

        var config = Map.ToEntity(req, organizationId);

        dbContext.LabourWelfareFundConfigurations.Add(config);
        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(config);

        await Send.CreatedAtAsync<GetLwfEndpoint>(new { id = config.Id }, response, cancellation: ct);
    }
}

public sealed class CreateLwfMapper : Mapper<CreateLwfRequest, LwfResponse, LabourWelfareFundConfiguration>
{
    public LabourWelfareFundConfiguration ToEntity(CreateLwfRequest r, Guid organizationId)
        => new()
        {
            OrganizationId = organizationId,
            State = r.State,
            StateCode = r.StateCode,
            EmployeeContributionAmount = r.EmployeeContributionAmount,
            EmployerContributionAmount = r.EmployerContributionAmount,
            DeductionCycle = r.DeductionCycle,
            Status = r.Status
        };

    public override LwfResponse FromEntity(LabourWelfareFundConfiguration config)
        => new()
        {
            DeletedAt = config.DeletedAt,
            Id = config.Id,
            State = config.State,
            StateCode = config.StateCode,
            EmployeeContributionAmount = config.EmployeeContributionAmount,
            EmployerContributionAmount = config.EmployerContributionAmount,
            DeductionCycle = config.DeductionCycle,
            Status = config.Status,
            ConcurrencyToken = config.xmin.ToString()
        };
}