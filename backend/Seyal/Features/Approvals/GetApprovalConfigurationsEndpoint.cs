using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Approvals;

public class GetApprovalConfigurationsRequest : GridifyQuery { }

public class GetApprovalConfigurationsEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetApprovalConfigurationsRequest, Paging<ApprovalConfigurationResponse>>
{
    public override void Configure()
    {
        Get("approvals/configurations");
        Policies(AppPermissions.ApprovalsManage);
    }

    public override async Task HandleAsync(GetApprovalConfigurationsRequest req, CancellationToken ct)
    {
        var page = await ApprovalConfigurationAccess.Visible(db, user).AsNoTracking()
                                                    .Select(ApprovalConfigurationAccess.Projection)
                                                    .GridifyAsync(req, ct);
        await ApprovalConfigurationAuthorization.PopulateAsync(db, user, page.Data, ct);
        await Send.OkAsync(page, ct);
    }
}