using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Resignations.Policies;

public class DeleteResignationPolicyRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class DeleteResignationPolicyEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<DeleteResignationPolicyRequest>
{
    public override void Configure()
    {
        Delete("policies/{id}");
        Group<ResignationsGroup>();
        Definition.RequirePermission(AppPermissions.ResignationsManage);
    }

    public override async Task HandleAsync(DeleteResignationPolicyRequest req, CancellationToken ct)
    {
        var policy = await db.ResignationPolicies
                             .AuthorizeScope(user, AppPermissions.ResignationsManage, includeOrganizationDefaults: true)
                             .SingleOrDefaultAsync(p => p.Id == req.Id, ct);

        if (policy == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        user.EnsureScope(AppPermissions.ResignationsManage, policy.BranchId);
        db.RequireVersion(policy, req.IfMatch);
        db.ResignationPolicies.Remove(policy);

        await db.SaveChangesAsync(ct);
        await Send.NoContentAsync(ct);
    }
}