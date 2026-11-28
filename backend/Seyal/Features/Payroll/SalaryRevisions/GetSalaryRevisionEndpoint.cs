using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.SalaryRevisions;

public class GetSalaryRevisionRequest
{
    public Guid Id { get; set; }

    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetSalaryRevisionEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetSalaryRevisionRequest, SalaryRevisionResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<SalaryRevisionGroup>();
        Definition.AnyPermission(
            AppPermissions.PayrollManage,
            AppPermissions.PayrollRead,
            AppPermissions.PayrollApprove);
    }

    public override async Task HandleAsync(GetSalaryRevisionRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var query = dbContext.SalaryRevisions.AuthorizeAnyScope(
                                 currentUser,
                                 [
                                     AppPermissions.PayrollManage, AppPermissions.PayrollRead,
                                     AppPermissions.PayrollApprove
                                 ])
                             .AsNoTracking()
                             .Where(r => r.Id == req.Id && r.OrganizationId == organizationId);

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var revision = await query.Select(SalaryRevisionResponse.Projection).FirstOrDefaultAsync(ct);

        if (revision == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await SalaryRevisionResponseNames.PopulateAsync(dbContext, [revision], ct);
        await Send.OkAsync(revision, ct);
    }
}