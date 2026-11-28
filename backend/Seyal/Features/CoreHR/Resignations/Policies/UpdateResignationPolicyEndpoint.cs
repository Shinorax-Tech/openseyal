using FluentValidation;
using Npgsql;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Resignations.Policies;

public class UpdateResignationPolicyRequest : CreateResignationPolicyRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class UpdateResignationPolicyValidator : Validator<UpdateResignationPolicyRequest>
{
    public UpdateResignationPolicyValidator()
    {
        RuleFor(r => r.RequiredNoticeDays).InclusiveBetween(0, 3650);
    }
}

public class UpdateResignationPolicyEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<UpdateResignationPolicyRequest, ResignationPolicyResponse>
{
    public override void Configure()
    {
        Patch("policies/{id}");
        Group<ResignationsGroup>();
        Definition.RequirePermission(AppPermissions.ResignationsManage);
    }

    public override async Task HandleAsync(UpdateResignationPolicyRequest req, CancellationToken ct)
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
        user.EnsureScope(AppPermissions.ResignationsManage, req.BranchId);
        db.RequireVersion(policy, req.IfMatch);

        if (req.BranchId.HasValue && !await db.Branches.AnyAsync(b => b.Id == req.BranchId, ct))
            throw new ApiException(404, "Branch not found.");
        if (await db.ResignationPolicies.AnyAsync(p => p.Id != policy.Id && p.BranchId == req.BranchId, ct))
            throw new ApiException(409, "A notice policy already exists for this scope.");

        policy.BranchId = req.BranchId;
        policy.RequiredNoticeDays = req.RequiredNoticeDays;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation
                                           })
        {
            throw new ApiException(409, "A notice policy already exists for this scope.");
        }
        var response = await db.ResignationPolicies.AsNoTracking().Where(p => p.Id == policy.Id)
                               .Select(ResignationPolicyResponse.Projection).SingleAsync(ct);
        await Send.OkAsync(response, ct);
    }
}