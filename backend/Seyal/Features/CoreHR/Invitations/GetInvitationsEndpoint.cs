using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Invitations;

public class GetInvitationsRequest : GridifyQuery { }

public class GetInvitationsEndpoint(AppDbContext dbContext,
                                    ICurrentUserService currentUser)
    : Endpoint<GetInvitationsRequest, Paging<InvitationResponse>>
{
    public override void Configure()
    {
        Get("onboarding/invitations");
        Group<CoreHRGroup>();
        Definition.AnyPermission(AppPermissions.EmployeesRead, AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(GetInvitationsRequest req, CancellationToken ct)
    {
        var query = dbContext.Invitations.AuthorizeAnyScope(
                                 currentUser,
                                 [AppPermissions.EmployeesRead, AppPermissions.EmployeesManage])
                             .AsNoTracking()
                             .Select(InvitationProjection.Response);

        var result = await query.GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}