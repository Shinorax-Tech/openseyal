using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

public class UpdateLeavePolicyEndpoint(AppDbContext dbContext,
                                       ICurrentUserService currentUser,
                                       ILeavePolicySyncService leavePolicies)
    : Endpoint<UpdateLeavePolicyRequest, LeavePolicyResponse, UpdateLeavePolicyMapper>
{
    public override void Configure()
    {
        Patch("{id}");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
    }

    public override async Task HandleAsync(UpdateLeavePolicyRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var organizationId = currentUser.OrganizationId!.Value;

        var policy = await dbContext.LeavePolicies.AuthorizeScope(
                                        currentUser,
                                        AppPermissions.LeavesManage)
                                    .FirstOrDefaultAsync(p => p.Id == req.Id && p.OrganizationId == organizationId, ct);

        if (policy == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(policy, req.IfMatch);

        var exists = await dbContext.LeavePolicies
                                    .AnyAsync(
                                        p => p.Id != req.Id &&
                                             p.OrganizationId == organizationId &&
                                             p.BranchId == req.BranchId &&
                                             p.Type == req.Type,
                                        ct);

        if (exists)
            throw new ApiException(400, "A leave policy for this type and branch already exists.");

        if (req.BranchId.HasValue && !await dbContext.Branches.AnyAsync(b => b.Id == req.BranchId, ct))
            throw new ApiException(400, "Invalid branch selected.", "BranchId");

        currentUser.EnsureScope(AppPermissions.LeavesManage, req.BranchId);
        var oldAllowance = policy.AccrualRate;
        Map.UpdateEntity(req, policy);

        await leavePolicies.PropagatePolicyDiffAsync(policy, oldAllowance, req.AccrualRate, ct);
        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var response = Map.FromEntity(policy);
        await Send.OkAsync(response, ct);
    }
}

public sealed class UpdateLeavePolicyMapper : Mapper<UpdateLeavePolicyRequest, LeavePolicyResponse, LeavePolicy>
{
    public override LeavePolicy UpdateEntity(UpdateLeavePolicyRequest r, LeavePolicy e)
    {
        e.BranchId = r.BranchId;
        e.Type = r.Type;
        e.AccrualRate = r.AccrualRate;
        e.Frequency = r.Frequency;
        e.MaxBalance = r.MaxBalance;
        e.MaxCarryForward = r.MaxCarryForward;
        e.ResetMonth = r.ResetMonth;

        return e;
    }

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