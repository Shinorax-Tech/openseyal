using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Employees.Supervisors;

public sealed record SupervisorInput(Guid SupervisorId, SupervisorType Type);

public class UpdateSupervisorsRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = "";

    public List<SupervisorInput> Supervisors { get; set; } = [];
}

public class UpdateSupervisorsEndpoint(AppDbContext db, ICurrentUserService user, IStorageService storage)
    : Endpoint<UpdateSupervisorsRequest, EmployeeResponse>
{
    public override void Configure()
    {
        Patch("employees/{id}/supervisors");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(UpdateSupervisorsRequest req, CancellationToken ct)
    {
        var employee = await SupervisorReplacement.ReplaceAsync(db, user, req, ct);
        var response = await db.Employees
                               .AsNoTracking().Where(e => e.Id == employee.Id)
                               .Select(EmployeeResponseProjection.Selector(storage.PublicCdnPrefix)).SingleAsync(ct);
        await Send.OkAsync(response, ct);
    }
}

internal static class SupervisorReplacement
{
    public static async Task<Employee> ReplaceAsync(AppDbContext db,
                                                    ICurrentUserService user,
                                                    UpdateSupervisorsRequest req,
                                                    CancellationToken ct,
                                                    bool persist = true)
    {
        if (req.Supervisors.Any(s
                => s.SupervisorId == Guid.Empty || s.SupervisorId == req.Id || !Enum.IsDefined(s.Type)) ||
            req.Supervisors.Select(s => s.SupervisorId).Distinct().Count() != req.Supervisors.Count)
        {
            throw new ApiException(
                400,
                "Supervisor IDs must be valid, distinct, and different from the employee.");
        }

        await using var tx = db.Database.CurrentTransaction == null
                                 ? await db.Database.BeginTransactionAsync(ct)
                                 : null;
        await HierarchyIntegrity.LoadAsync(db, true, ct);
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Employees\" WHERE \"OrganizationId\" = {user.OrganizationId!.Value} AND \"Id\" = {req.Id} FOR UPDATE",
            ct);
        var employee =
            await db.Employees.AuthorizeScope(user, AppPermissions.EmployeesManage)
                    .SingleOrDefaultAsync(e => e.Id == req.Id, ct) ??
            throw new ApiException(404, "Employee not found.");

        db.RequireVersion(employee, req.IfMatch);

        var ids = req.Supervisors.Select(s => s.SupervisorId).ToArray();

        if (await db.Employees.CountAsync(e => ids.Contains(e.Id) && e.Status == EmployeeStatus.Active, ct) !=
            ids.Length)
            throw new ApiException(400, "Every supervisor must be an active employee in this organization.");

        var existing = await db.EmployeeSupervisors
                               .IgnoreQueryFilters(["SoftDelete"])
                               .Where(s => s.EmployeeId == req.Id).ToListAsync(ct);
        foreach (var old in existing.Where(s => s.DeletedAt == null && !ids.Contains(s.SupervisorId)))
            db.EmployeeSupervisors.Remove(old);

        foreach (var input in req.Supervisors)
        {
            var link = existing.Where(s => s.SupervisorId == input.SupervisorId).OrderBy(s => s.DeletedAt.HasValue)
                               .ThenByDescending(s => s.CreatedAt).FirstOrDefault();

            if (link == null)
            {
                db.EmployeeSupervisors.Add(
                    new()
                    {
                        OrganizationId = employee.OrganizationId, EmployeeId = employee.Id,
                        SupervisorId = input.SupervisorId,
                        Type = input.Type
                    });
            }
            else
            {
                link.DeletedAt = null;
                link.Type = input.Type;
            }
        }
        db.Entry(employee).Property(e => e.UpdatedAt).IsModified = true;
        if (persist)
            await db.SaveChangesAsync(ct);
        if (tx != null)
            await tx.CommitAsync(ct);

        return employee;
    }
}