using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Invitations;

public class GetInvitationRequest
{
    public Guid Id { get; set; }
}

public class GetInvitationEndpoint(AppDbContext dbContext,
                                   ICurrentUserService currentUser)
    : Endpoint<GetInvitationRequest, InvitationResponse>
{
    public override void Configure()
    {
        Get("onboarding/invitations/{id}");
        Group<CoreHRGroup>();
        Definition.AnyPermission(AppPermissions.EmployeesRead, AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(GetInvitationRequest req, CancellationToken ct)
    {
        var invitation = await dbContext.Invitations.AuthorizeAnyScope(
                                            currentUser,
                                            [AppPermissions.EmployeesRead, AppPermissions.EmployeesManage])
                                        .AsNoTracking()
                                        .Where(i => i.Id == req.Id)
                                        .Select(InvitationProjection.Response)
                                        .FirstOrDefaultAsync(ct);

        if (invitation == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(invitation, ct);
    }
}