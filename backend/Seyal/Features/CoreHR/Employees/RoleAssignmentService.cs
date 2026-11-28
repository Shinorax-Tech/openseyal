using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Employees;

public sealed record RoleAssignmentInput(Guid RoleId,
                                         Guid? BranchId,
                                         Guid? DepartmentId = null,
                                         bool DirectReportsOnly = false);

public sealed record RoleAssignmentResponse(Guid Id,
                                            Guid RoleId,
                                            string RoleName,
                                            Guid? BranchId,
                                            string? BranchName,
                                            string ConcurrencyToken,
                                            Guid? DepartmentId = null,
                                            string? DepartmentName = null,
                                            bool DirectReportsOnly = false)
{
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }
    public RoleAssignmentDenialCode? EditDenialReason { get; set; }
    public RoleAssignmentDenialCode? DeleteDenialReason { get; set; }
}

public class RoleAssignmentService(AppDbContext db, ICurrentUserService user)
{
    public static IQueryable<Employee> EditableEmployees(AppDbContext db,
                                                         ICurrentUserService user,
                                                         bool excludeSelf = false)
        => user.GetScope(AppPermissions.RolesManage).IsGlobal
               ? db.Employees
               : db.Employees.AuthorizeScope(user, AppPermissions.RoleAssignmentsManage)
                   .Where(e => !excludeSelf || e.UserId != user.UserId);

    public async Task<Employee> ReplaceAsync(Guid employeeId,
                                             string ifMatch,
                                             List<RoleAssignmentInput> desired,
                                             CancellationToken ct,
                                             bool persist = true)
    {
        if (desired == null ||
            desired.Distinct().Count() != desired.Count ||
            desired.Any(a
                => a.RoleId == Guid.Empty ||
                   a.BranchId == Guid.Empty ||
                   a.DepartmentId == Guid.Empty ||
                   (a.DepartmentId.HasValue && !a.BranchId.HasValue) ||
                   (a.DirectReportsOnly && (a.BranchId.HasValue || a.DepartmentId.HasValue))))
            throw new ApiException(400, "Assignments must be non-null, unique, and contain valid IDs.");
        if (!ConcurrencyTokenHelper.TryParseHeader(ifMatch, out var xmin))
            throw new ApiException(400, "Invalid If-Match.");

        await using var tx = db.Database.CurrentTransaction == null
                                 ? await db.Database.BeginTransactionAsync(ct)
                                 : null;
        var organizationId = user.OrganizationId!.Value;
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Organizations\" WHERE \"Id\" = {organizationId} FOR UPDATE",
            ct);
        var global = user.GetScope(AppPermissions.RolesManage).IsGlobal;
        var employees = EditableEmployees(db, user);
        var employee = await employees.Include(e => e.User).SingleOrDefaultAsync(e => e.Id == employeeId, ct) ??
                       throw new ApiException(404, "Employee not found.");

        if (employee.xmin != xmin)
            throw new ApiException(412, "Employee roles have changed.");
        if (!global && employee.UserId == user.UserId)
            throw new ApiException(403, "Delegated administrators cannot change their own assignments.");

        var existing = await db.UserRoles
                               .IgnoreQueryFilters(["SoftDelete"]).Include(g => g.Role)
                               .ThenInclude(r => r.Permissions)
                               .Where(g => g.UserId == employee.UserId).ToListAsync(ct);

        bool CanDelegate(Guid? branch, Guid? department, bool reports, Role role)
            => RoleAssignmentAccess.DelegationDenial(user, branch, department, reports, role) == null;

        var editable = existing.Where(g => CanDelegate(g.BranchId, g.DepartmentId, g.DirectReportsOnly, g.Role))
                               .ToArray();

        // GET returns all grants. Allow unchanged active grants outside the delegate's authority
        // to round-trip, while preserving them even when omitted from the scoped replacement.
        var preserved = existing.Where(g => g.DeletedAt == null && !editable.Contains(g))
                                .Select(g => new RoleAssignmentInput(
                                    g.RoleId,
                                    g.BranchId,
                                    g.DepartmentId,
                                    g.DirectReportsOnly)).ToHashSet();
        var desiredEditable = desired.Where(a => !preserved.Contains(a)).ToArray();
        var roleIds = desiredEditable.Select(a => a.RoleId).Distinct().ToArray();
        var roles = await db.Roles.Include(r => r.Permissions).Where(r => roleIds.Contains(r.Id))
                            .ToDictionaryAsync(r => r.Id, ct);

        if (roles.Count != roleIds.Length)
            throw new ApiException(400, "One or more roles are invalid.");

        foreach (var input in desiredEditable)
        {
            var role = roles[input.RoleId];

            if (role.Name == AppRoles.Admin &&
                (input.BranchId != null || input.DepartmentId != null || input.DirectReportsOnly))
                throw new ApiException(400, "Admin assignments must be global.");
            if (input.BranchId.HasValue && !await db.Branches.AnyAsync(b => b.Id == input.BranchId, ct))
                throw new ApiException(400, "Invalid branch.");
            if (input.DepartmentId.HasValue &&
                !await db.Departments.AnyAsync(d => d.Id == input.DepartmentId && d.BranchId == input.BranchId, ct))
                throw new ApiException(400, "Department must belong to the selected branch.");
            if (!CanDelegate(input.BranchId, input.DepartmentId, input.DirectReportsOnly, role))
                throw new ApiException(403, "Delegated assignment exceeds your permission scope.");
        }

        foreach (var grant in editable.Where(g
                     => g.DeletedAt == null &&
                        !desired.Contains(new(g.RoleId, g.BranchId, g.DepartmentId, g.DirectReportsOnly))))
        {
            if (grant.Role.Name == AppRoles.Admin &&
                grant.BranchId == null &&
                await RoleAssignmentAccess.ActiveGlobalAdmins(db).CountAsync(g => g.RoleId == grant.RoleId, ct) <=
                1)
                throw new ApiException(409, "Cannot remove the last active global Admin.");

            db.UserRoles.Remove(grant);
        }

        foreach (var input in desiredEditable)
        {
            var grant = existing.FirstOrDefault(g
                => g.RoleId == input.RoleId &&
                   g.BranchId == input.BranchId &&
                   g.DepartmentId == input.DepartmentId &&
                   g.DirectReportsOnly == input.DirectReportsOnly);

            if (grant == null)
            {
                db.UserRoles.Add(
                    new()
                    {
                        OrganizationId = organizationId, UserId = employee.UserId, RoleId = input.RoleId,
                        BranchId = input.BranchId, DepartmentId = input.DepartmentId,
                        DirectReportsOnly = input.DirectReportsOnly
                    });
            }
            else if (grant.DeletedAt != null)
                grant.DeletedAt = null;
        }
        db.Entry(employee).Property(e => e.xmin).OriginalValue = xmin;
        db.Entry(employee).Property(e => e.UpdatedAt).IsModified = true;
        if (persist)
            await db.SaveChangesAsync(ct);
        if (tx != null)
            await tx.CommitAsync(ct);

        return employee;
    }
}