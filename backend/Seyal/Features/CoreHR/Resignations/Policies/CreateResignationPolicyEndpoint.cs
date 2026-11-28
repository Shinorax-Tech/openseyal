using FluentValidation;
using Npgsql;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Resignations.Policies;

public class CreateResignationPolicyRequest
{
    public Guid? BranchId { get; set; }
    public int RequiredNoticeDays { get; set; } = 30;
}

public class CreateResignationPolicyValidator : Validator<CreateResignationPolicyRequest>
{
    public CreateResignationPolicyValidator()
    {
        RuleFor(r => r.RequiredNoticeDays).InclusiveBetween(0, 3650);
    }
}

public class CreateResignationPolicyEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<CreateResignationPolicyRequest, ResignationPolicyResponse>
{
    public override void Configure()
    {
        Post("policies");
        Group<ResignationsGroup>();
        Definition.RequirePermission(AppPermissions.ResignationsManage);
    }

    public override async Task HandleAsync(CreateResignationPolicyRequest req, CancellationToken ct)
    {
        user.EnsureScope(AppPermissions.ResignationsManage, req.BranchId);

        if (req.BranchId.HasValue && !await db.Branches.AnyAsync(b => b.Id == req.BranchId, ct))
            throw new ApiException(404, "Branch not found.");
        if (await db.ResignationPolicies.AnyAsync(p => p.BranchId == req.BranchId, ct))
            throw new ApiException(409, "A notice policy already exists for this scope.");

        var policy = new ResignationPolicy
        {
            OrganizationId = user.OrganizationId!.Value, BranchId = req.BranchId,
            RequiredNoticeDays = req.RequiredNoticeDays
        };
        db.ResignationPolicies.Add(policy);

        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation
                                           })
        {
            throw new ApiException(409, "A notice policy already exists for this scope.");
        }
        var response = await db.ResignationPolicies.AsNoTracking().Where(p => p.Id == policy.Id)
                               .Select(ResignationPolicyResponse.Projection).SingleAsync(ct);
        await Send.CreatedAtAsync<GetResignationPolicyEndpoint>(new { id = policy.Id }, response, cancellation: ct);
    }
}