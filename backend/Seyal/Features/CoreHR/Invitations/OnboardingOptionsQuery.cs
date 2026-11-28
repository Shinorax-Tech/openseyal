using System.Linq.Expressions;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Invitations;

internal static class OnboardingOptionsQuery
{
    public static async Task ValidateContextAsync(AppDbContext db,
                                                  ICurrentUserService user,
                                                  Guid branchId,
                                                  Guid? departmentId,
                                                  CancellationToken ct)
    {
        if (branchId == Guid.Empty || departmentId == Guid.Empty)
            throw new ApiException(400, "A valid branch and optional department are required.");
        if (!user.GetScope(AppPermissions.EmployeesManage).Allows(branchId, departmentId) &&
            !user.GetScope(AppPermissions.OrganizationManage).Allows(branchId, departmentId))
            throw new ApiException(403, "Onboarding options are outside your permission scope.");
        if (!await db.Branches.AsNoTracking().AnyAsync(b => b.Id == branchId, ct))
            throw new ApiException(404, "Branch not found.");
        if (departmentId.HasValue &&
            !await db.Departments.AsNoTracking()
                     .AnyAsync(d => d.Id == departmentId && d.BranchId == branchId, ct))
            throw new ApiException(400, "Department must belong to the selected branch.");
    }

    public static async Task<Paging<T>> PageAsync<T>(IQueryable<T> query,
                                                     GridifyQuery req,
                                                     IGridifyMapper<T> mapper,
                                                     CancellationToken ct,
                                                     Expression<Func<T, object?>>? organizationWide = null)
    {
        if (req.Page < 1 || req.PageSize < 1)
            throw new ApiException(400, "Page and PageSize must be positive.");

        var order = string.IsNullOrWhiteSpace(req.OrderBy) ? "Name,Id" : req.OrderBy;
        if (!order.Split(',').Any(t => t.Trim().Split(' ')[0].Equals("Id", StringComparison.OrdinalIgnoreCase)))
            order += ",Id";
        var grid = new GridifyQuery
        {
            Page = req.Page, PageSize = req.PageSize, Filter = req.Filter, OrderBy = order
        };

        try
        {
            if (organizationWide != null)
            {
                // Validate caller fields before adding the private scope-ordering map.
                query.ApplyFiltering(grid.Filter, mapper);
                query.ApplyOrdering(grid.OrderBy, mapper);
                mapper.AddMap("__organizationWide", organizationWide);
                grid.OrderBy = "__organizationWide," + grid.OrderBy;
            }

            return await query.GridifyAsync(grid, ct, mapper);
        }
        catch (Exception ex) when (ex is GridifyFilteringException or
                                         GridifyOrderingException or
                                         GridifyMapperException or
                                         GridifyQueryException or
                                         FormatException or
                                         OverflowException or
                                         ArgumentException)
        {
            throw new ApiException(400, "Invalid onboarding option filter or ordering.");
        }
    }

    public static async Task ValidateScheduleContextAsync(AppDbContext db,
                                                          ICurrentUserService user,
                                                          OnboardingScheduleOptionsRequest req,
                                                          CancellationToken ct)
    {
        if (req.BranchId.HasValue)
            await ValidateContextAsync(db, user, req.BranchId.Value, req.DepartmentId, ct);
        else if (req.DepartmentId.HasValue)
            throw new ApiException(400, "Department requires a selected branch.");
    }

    public static async Task<Paging<OnboardingOption>> PageSchedulesAsync(IQueryable<OnboardingScheduleOption> query,
                                                                          OnboardingScheduleOptionsRequest req,
                                                                          CancellationToken ct)
    {
        var page = await PageAsync(
                       query,
                       req,
                       new GridifyMapper<OnboardingScheduleOption>()
                           .AddMap("id", x => x.Id).AddMap("name", x => x.Name),
                       ct,
                       req.BranchId.HasValue ? x => x.BranchId == null : null);

        return new()
        {
            Count = page.Count,
            Data = page.Data.Select(o => new OnboardingOption { Id = o.Id, Name = o.Name })
        };
    }

    public static Task<Paging<OnboardingOption>> PageAsync(IQueryable<OnboardingOption> query,
                                                           OnboardingOptionsRequest req,
                                                           CancellationToken ct)
        => PageAsync(
            query,
            req,
            new GridifyMapper<OnboardingOption>()
                .AddMap("id", x => x.Id).AddMap("name", x => x.Name),
            ct);
}