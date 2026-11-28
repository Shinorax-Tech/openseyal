using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Employees;

public class RestoreEmployeeRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestoreEmployeeEndpoint(AppDbContext dbContext,
                                     ICurrentUserService currentUser,
                                     IStorageService storageService)
    : Endpoint<RestoreEmployeeRequest, EmployeeResponse, UpdateEmployeeMapper>
{
    public override void Configure()
    {
        // This endpoint acts as a reversal of a Termination.
        Post("employees/{id}/restore");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(RestoreEmployeeRequest req, CancellationToken ct)
    {
        var employee = await dbContext.Employees.AuthorizeScope(
                                          currentUser,
                                          AppPermissions.EmployeesManage)
                                      .IgnoreQueryFilters(["SoftDelete"])
                                      .Include(e => e.User)
                                      .ThenInclude(u => u.Roles.Where(ur => ur.DeletedAt == null))
                                      .ThenInclude(ur => ur.Role)
                                      .Include(e => e.Department)
                                      .Include(e => e.Designation)
                                      .Include(e => e.Branch)
                                      .Include(e => e.Supervisors).ThenInclude(s => s.Supervisor)
                                      .ThenInclude(s => s.User)
                                      .Include(e => e.WorkWeekProfile)
                                      .Include(e => e.Shift)
                                      .Include(e => e.ProfileImage)
                                      .Include(e => e.Address)
                                      .FirstOrDefaultAsync(e => e.Id == req.Id, ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var isTerminated = employee.Status == EmployeeStatus.Separated;

        if (!isTerminated)
            throw new ApiException(400, "This employee is not currently separated.");

        // Prevent uniqueness collision with active employee codes
        if (!string.IsNullOrWhiteSpace(employee.EmployeeCode))
        {
            var codeConflict = await dbContext.Employees
                                              .AnyAsync(
                                                  e => e.OrganizationId == employee.OrganizationId &&
                                                       e.Id != employee.Id &&
                                                       e.EmployeeCode != null &&
                                                       EF.Functions.ILike(e.EmployeeCode, employee.EmployeeCode) &&
                                                       e.DeletedAt == null,
                                                  ct);

            if (codeConflict)
            {
                throw new ApiException(
                    409,
                    $"Cannot restore this employee because their EmployeeCode '{employee.EmployeeCode}' is currently assigned to another active employee.");
            }
        }

        // Check if the user is already attached to another organization
        var userInOtherOrganization = await dbContext.Users
                                                     .AnyAsync(
                                                         u => u.Id == employee.UserId &&
                                                              u.OrganizationId != employee.OrganizationId,
                                                         ct);

        if (userInOtherOrganization)
        {
            throw new ApiException(
                409,
                "Cannot restore this employee because their user account is now associated with another organization.");
        }

        // Soft-delete the most recent active separation record to clear the ledger
        var separation = await dbContext.EmployeeSeparations
                                        .Where(s => s.EmployeeId == employee.Id)
                                        .OrderByDescending(s => s.CreatedAt)
                                        .FirstOrDefaultAsync(ct);

        if (separation != null)
            dbContext.EmployeeSeparations.Remove(separation);

        dbContext.RequireVersion(employee, req.IfMatch);

        // Restore to Active and clear Exit Date
        employee.Status = EmployeeStatus.Active;
        employee.ExitDate = null;
        employee.DeletedAt = null;

        await dbContext.SaveChangesAsync(ct);

        await new EmployeeRestoredEvent
        {
            OrganizationId = employee.OrganizationId,
            BranchId = employee.BranchId ?? Guid.Empty,
            EmployeeId = employee.Id
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        var response = Map.FromEntity(
            employee,
            storageService.GetPublicUrl(employee.ProfileImage?.ObjectKey));
        await Send.OkAsync(response, ct);
    }
}