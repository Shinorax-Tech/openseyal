using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Branches;

public class DeleteBranchRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class DeleteBranchEndpoint(AppDbContext dbContext,
                                  ICurrentUserService currentUser,
                                  ITimezoneService tzService) : Endpoint<DeleteBranchRequest>
{
    public override void Configure()
    {
        Delete("branches/{id}");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.OrganizationManage);
    }

    public override async Task HandleAsync(DeleteBranchRequest req, CancellationToken ct)
    {
        var branch = await dbContext.Branches.AuthorizeScope(currentUser, AppPermissions.OrganizationManage)
                                    .FirstOrDefaultAsync(b => b.Id == req.Id, ct);

        if (branch == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(branch, req.IfMatch);

        var hasEmployees = await dbContext.EmployeeAssignments.AnyAsync(
                               a => a.BranchId == req.Id &&
                                    a.CancelledAt == null &&
                                    (a.EffectiveTo == null || a.EffectiveTo > currentUser.ScopeDate),
                               ct);

        if (hasEmployees)
            throw new ApiException(409, "Cannot delete this branch because employees are currently assigned to it.");

        var hasDepartments = await dbContext.Departments.AnyAsync(d => d.BranchId == req.Id, ct);

        if (hasDepartments)
        {
            throw new ApiException(
                409,
                "Cannot delete this branch because departments are currently assigned to it. Reassign or delete them first.");
        }

        var hasDesignations = await dbContext.Designations.AnyAsync(d => d.Department.BranchId == req.Id, ct);

        if (hasDesignations)
        {
            throw new ApiException(
                409,
                "Cannot delete this branch because designations are currently assigned to it. Reassign or delete them first.");
        }

        if (branch.IsHq)
        {
            var otherBranchesExist = await dbContext.Branches.AnyAsync(b => b.Id != req.Id, ct);

            if (otherBranchesExist)
            {
                throw new ApiException(
                    409,
                    "Cannot delete the HQ branch. Please assign HQ status to another branch first.");
            }
        }

        var organizationId = branch.OrganizationId;
        var branchId = branch.Id;
        var wasHq = branch.IsHq;

        dbContext.Branches.Remove(branch);

        await dbContext.SaveChangesAsync(ct);

        await tzService.ClearBranchTimezoneCacheAsync(organizationId, branchId, wasHq, ct);

        await Send.NoContentAsync(ct);
    }
}