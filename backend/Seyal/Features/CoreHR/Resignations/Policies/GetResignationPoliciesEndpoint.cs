using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Resignations.Policies;

public class GetResignationPoliciesRequest : GridifyQuery { }

public class GetResignationPoliciesEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetResignationPoliciesRequest, Paging<ResignationPolicyResponse>>
{
    public override void Configure()
    {
        Get("policies");
        Group<ResignationsGroup>();
        Policies(AppPermissions.ResignationsManage);
    }

    public override async Task HandleAsync(GetResignationPoliciesRequest req, CancellationToken ct)
        => await Send.OkAsync(
               await db.ResignationPolicies.AuthorizeScope(
                           user,
                           AppPermissions.ResignationsManage,
                           includeOrganizationDefaults: true)
                       .AsNoTracking().Select(ResignationPolicyResponse.Projection).GridifyAsync(req, ct),
               ct);
}