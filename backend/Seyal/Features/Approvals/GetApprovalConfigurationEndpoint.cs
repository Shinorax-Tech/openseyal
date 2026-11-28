using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Approvals;

public class GetApprovalConfigurationEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<ApprovalConfigurationIdRequest, ApprovalConfigurationResponse>
{
    public override void Configure()
    {
        Get("approvals/configurations/{id}");
        Policies(AppPermissions.ApprovalsManage);
    }

    public override async Task HandleAsync(ApprovalConfigurationIdRequest req, CancellationToken ct)
    {
        var response = await ApprovalConfigurationAccess.Visible(db, user).AsNoTracking().Where(c => c.Id == req.Id)
                                                        .Select(ApprovalConfigurationAccess.Projection)
                                                        .SingleOrDefaultAsync(ct);

        if (response == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        await ApprovalConfigurationAuthorization.PopulateAsync(db, user, [response], ct);
        await Send.OkAsync(response, ct);
    }
}