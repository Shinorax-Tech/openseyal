using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Approvals;

public class UpdateApprovalConfigurationRequest : ApprovalConfigurationInput
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = "";
}

public class UpdateApprovalConfigurationEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<UpdateApprovalConfigurationRequest, ApprovalConfigurationResponse>
{
    public override void Configure()
    {
        Patch("approvals/configurations/{id}");
        Definition.RequirePermission(AppPermissions.ApprovalsManage);
    }

    public override async Task HandleAsync(UpdateApprovalConfigurationRequest req, CancellationToken ct)
    {
        var configuration =
            await ApprovalConfigurationAccess.Visible(db, user).SingleOrDefaultAsync(c => c.Id == req.Id, ct) ??
            throw new ApiException(404, "Approval configuration not found.");
        await ApprovalConfigurationAccess.RequireAsync(db, user, configuration, ct);
        db.RequireVersion(configuration, req.IfMatch);
        await ApprovalConfigurationAccess.ApplyAsync(db, user, configuration, req, ct);
        await db.SaveChangesAsync(ct);
        var response = await db.ApprovalConfigurations.Where(c => c.Id == req.Id)
                               .Select(ApprovalConfigurationAccess.Projection).SingleAsync(ct);
        await ApprovalConfigurationAuthorization.PopulateAsync(db, user, [response], ct);
        await Send.OkAsync(response, ct);
    }
}