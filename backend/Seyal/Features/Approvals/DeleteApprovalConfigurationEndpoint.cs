using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Approvals;

public class DeleteApprovalConfigurationRequest : ApprovalConfigurationIdRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = "";
}

public class DeleteApprovalConfigurationEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<DeleteApprovalConfigurationRequest>
{
    public override void Configure()
    {
        Delete("approvals/configurations/{id}");
        Definition.RequirePermission(AppPermissions.ApprovalsManage);
    }

    public override async Task HandleAsync(DeleteApprovalConfigurationRequest req, CancellationToken ct)
    {
        var configuration =
            await ApprovalConfigurationAccess.Visible(db, user).SingleOrDefaultAsync(c => c.Id == req.Id, ct) ??
            throw new ApiException(404, "Approval configuration not found.");
        await ApprovalConfigurationAccess.RequireAsync(db, user, configuration, ct);
        db.RequireVersion(configuration, req.IfMatch);
        db.ApprovalConfigurations.Remove(configuration);
        await db.SaveChangesAsync(ct);
        await Send.NoContentAsync(ct);
    }
}