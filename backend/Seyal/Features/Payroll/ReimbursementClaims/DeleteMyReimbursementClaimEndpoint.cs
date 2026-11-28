using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.ReimbursementClaims;

public class DeleteMyReimbursementClaimRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeleteMyReimbursementClaimEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<DeleteMyReimbursementClaimRequest>
{
    public override void Configure()
    {
        Delete("me/{id}");
        Group<ReimbursementClaimGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(DeleteMyReimbursementClaimRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        var claim = await dbContext.ReimbursementClaims.AuthorizeScope(currentUser, "", true)
                                   .FirstOrDefaultAsync(
                                       c => c.Id == req.Id &&
                                            c.OrganizationId == organizationId &&
                                            c.EmployeeId == employeeId,
                                       ct);

        if (claim == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(claim, req.IfMatch);

        if (claim.Status != RequestStatus.Pending)
        {
            throw new ApiException(
                409,
                $"Cannot delete a claim that is currently {claim.Status}. Please contact HR to reject or adjust it.");
        }

        dbContext.ReimbursementClaims.Remove(claim);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}