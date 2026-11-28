using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Approvals;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Approvals;

public class CreateApprovalConfigurationEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<ApprovalConfigurationInput, ApprovalConfigurationResponse>
{
    public override void Configure()
    {
        Post("approvals/configurations");
        Definition.RequirePermission(AppPermissions.ApprovalsManage);
    }

    public override async Task HandleAsync(ApprovalConfigurationInput req, CancellationToken ct)
    {
        var configuration = new ApprovalConfiguration { OrganizationId = user.OrganizationId!.Value };
        await ApprovalConfigurationAccess.ApplyAsync(db, user, configuration, req, ct);
        db.ApprovalConfigurations.Add(configuration);
        await db.SaveChangesAsync(ct);
        var response = await db.ApprovalConfigurations.Where(c => c.Id == configuration.Id)
                               .Select(ApprovalConfigurationAccess.Projection).SingleAsync(ct);
        await ApprovalConfigurationAuthorization.PopulateAsync(db, user, [response], ct);
        await Send.CreatedAtAsync<GetApprovalConfigurationEndpoint>(
            new { id = configuration.Id },
            response,
            cancellation: ct);
    }
}