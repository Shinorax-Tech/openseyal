using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

public class CreateLeavePolicyEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<CreateLeavePolicyRequest, LeavePolicyResponse, CreateLeavePolicyMapper>
{
    public override void Configure()
    {
        Post("");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
    }

    public override async Task HandleAsync(CreateLeavePolicyRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.LeavesManage, req.BranchId);
        var organizationId = currentUser.OrganizationId!.Value;

        if (req.BranchId.HasValue)
        {
            var branchExists =
                await dbContext.Branches.AnyAsync(
                    b => b.Id == req.BranchId.Value && b.OrganizationId == organizationId,
                    ct);

            if (!branchExists)
                throw new ApiException(400, "Invalid branch selected.", "BranchId");
        }

        var exists = await dbContext.LeavePolicies.AuthorizeScope(
                                        currentUser,
                                        AppPermissions.LeavesManage)
                                    .AnyAsync(
                                        p => p.OrganizationId == organizationId &&
                                             p.BranchId == req.BranchId &&
                                             p.Type == req.Type,
                                        ct);

        if (exists)
            throw new ApiException(400, "A leave policy for this type and branch already exists.");

        var policy = Map.ToEntity(req);
        policy.OrganizationId = organizationId;

        dbContext.LeavePolicies.Add(policy);
        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(policy);
        await Send.CreatedAtAsync<GetLeavePolicyEndpoint>(new { id = policy.Id }, response, cancellation: ct);
    }
}

public sealed class CreateLeavePolicyMapper : Mapper<CreateLeavePolicyRequest, LeavePolicyResponse, LeavePolicy>
{
    public override LeavePolicy ToEntity(CreateLeavePolicyRequest r)
        => new()
        {
            BranchId = r.BranchId,
            Type = r.Type,
            AccrualRate = r.AccrualRate,
            Frequency = r.Frequency,
            MaxBalance = r.MaxBalance,
            MaxCarryForward = r.MaxCarryForward,
            ResetMonth = r.ResetMonth
        };

    public override LeavePolicyResponse FromEntity(LeavePolicy e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            BranchId = e.BranchId,
            BranchName = e.Branch?.Name,
            Type = e.Type,
            AccrualRate = e.AccrualRate,
            Frequency = e.Frequency,
            MaxBalance = e.MaxBalance,
            MaxCarryForward = e.MaxCarryForward,
            ResetMonth = e.ResetMonth,
            CreatedAt = e.CreatedAt,
            ConcurrencyToken = e.xmin.ToString()
        };
}