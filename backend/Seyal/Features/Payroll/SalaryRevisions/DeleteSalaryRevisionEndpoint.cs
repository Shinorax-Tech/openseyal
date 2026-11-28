using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.SalaryRevisions;

public class DeleteSalaryRevisionRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeleteSalaryRevisionEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<DeleteSalaryRevisionRequest>
{
    public override void Configure()
    {
        Delete("{id}");
        Group<SalaryRevisionGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(DeleteSalaryRevisionRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var revision = await dbContext.SalaryRevisions.AuthorizeScope(
                                          currentUser,
                                          AppPermissions.PayrollManage)
                                      .FirstOrDefaultAsync(
                                          r => r.Id == req.Id && r.OrganizationId == organizationId,
                                          ct);

        if (revision == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(revision, req.IfMatch);

        // Business Rule: Cannot delete a revision that has been physically applied to the Salary timeline.
        if (revision.RevisionStatus == RevisionStatus.Approved)
        {
            throw new ApiException(
                409,
                "Cannot delete an Approved salary revision because it has already modified the employee's salary timeline.");
        }

        dbContext.SalaryRevisions.Remove(revision);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}