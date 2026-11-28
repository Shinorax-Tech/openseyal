using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Resignations.Policies;

public class GetResignationPolicyEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<ResignationIdRequest, ResignationPolicyResponse>
{
    public override void Configure()
    {
        Get("policies/{id}");
        Group<ResignationsGroup>();
        Policies(AppPermissions.ResignationsManage);
    }

    public override async Task HandleAsync(ResignationIdRequest req, CancellationToken ct)
    {
        var response = await db.ResignationPolicies.AuthorizeScope(
                                   user,
                                   AppPermissions.ResignationsManage,
                                   includeOrganizationDefaults: true)
                               .AsNoTracking().Where(p => p.Id == req.Id).Select(ResignationPolicyResponse.Projection)
                               .SingleOrDefaultAsync(ct);

        if (response == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        await Send.OkAsync(response, ct);
    }
}