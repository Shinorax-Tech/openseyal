using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Branches;

public class RestoreBranchRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestoreBranchEndpoint(AppDbContext dbContext,
                                   ICurrentUserService currentUser,
                                   ITimezoneService tzService) : Endpoint<RestoreBranchRequest, BranchResponse>
{
    public override void Configure()
    {
        Post("branches/{id}/restore");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.OrganizationManage);
    }

    public override async Task HandleAsync(RestoreBranchRequest req, CancellationToken ct)
    {
        var branch = await dbContext.Branches.AuthorizeScope(currentUser, AppPermissions.OrganizationManage)
                                    .IgnoreQueryFilters(["SoftDelete"])
                                    .Include(b => b.WorkWeekProfile)
                                    .FirstOrDefaultAsync(b => b.Id == req.Id && b.DeletedAt != null, ct);

        if (branch == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

        // HQ promotion fallback if this is the only branch being restored and no other branches exist
        var hasOtherActiveBranches = await dbContext.Branches
                                                    .AnyAsync(
                                                        b => b.OrganizationId == branch.OrganizationId &&
                                                             b.Id != branch.Id,
                                                        ct);

        if (!hasOtherActiveBranches)
            branch.IsHq = true;
        else if (branch.IsHq)
        {
            var existingHq = await dbContext.Branches.FirstOrDefaultAsync(b => b.IsHq, ct);
            if (existingHq != null)
                branch.IsHq = false;
        }

        dbContext.RequireVersion(branch, req.IfMatch);

        branch.DeletedAt = null;

        await dbContext.SaveChangesAsync(ct);

        await transaction.CommitAsync(ct);
        await tzService.UpdateBranchTimezoneCacheAsync(
            branch.OrganizationId,
            branch.Id,
            branch.Timezone,
            branch.IsHq,
            ct);

        await Send.OkAsync(
            new()
            {
                Id = branch.Id,
                Name = branch.Name,
                Code = branch.Code,
                IsHq = branch.IsHq,
                Timezone = branch.Timezone,
                Currency = branch.Currency,
                EmployeeCodePattern = branch.EmployeeCodePattern,
                WorkWeekProfileId = branch.WorkWeekProfileId,
                WorkWeekProfileName = branch.WorkWeekProfile?.Name,
                ConcurrencyToken = branch.xmin.ToString()
            },
            ct);
    }
}