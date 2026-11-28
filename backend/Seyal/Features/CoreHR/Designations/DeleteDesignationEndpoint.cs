using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Designations;

public class DeleteDesignationRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class DeleteDesignationEndpoint(AppDbContext dbContext,
                                       ICurrentUserService currentUser) : Endpoint<DeleteDesignationRequest>
{
    public override void Configure()
    {
        Delete("designations/{id}");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.DesignationsManage);
    }

    public override async Task HandleAsync(DeleteDesignationRequest req, CancellationToken ct)
    {
        var designation = await dbContext.Designations
                                         .AuthorizeScope(
                                             currentUser,
                                             AppPermissions.DesignationsManage).FirstOrDefaultAsync(
                                             d => d.Id == req.Id,
                                             ct);

        if (designation == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(designation, req.IfMatch);

        var assignedEmployeesCount = await dbContext.Employees.CountAsync(e => e.DesignationId == req.Id, ct);

        if (assignedEmployeesCount > 0)
        {
            throw new ApiException(
                409,
                $"Cannot delete this designation because {assignedEmployeesCount} employee(s) are currently assigned to it.");
        }

        var subDesignationCount = await dbContext.Designations.CountAsync(d => d.ParentDesignationId == req.Id, ct);

        if (subDesignationCount > 0)
        {
            throw new ApiException(
                409,
                $"Cannot delete this designation because it is the parent of {subDesignationCount} other designation(s). Reassign them first.");
        }

        dbContext.Designations.Remove(designation);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}