using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Payroll.ReimbursementClaims;

public class GetReimbursementClaimRequest
{
    public Guid Id { get; set; }
}

public class GetReimbursementClaimEndpoint(AppDbContext dbContext,
                                           ICurrentUserService currentUser,
                                           IStorageService storageService)
    : Endpoint<GetReimbursementClaimRequest, ReimbursementClaimResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<ReimbursementClaimGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetReimbursementClaimRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var claim = await dbContext.ReimbursementClaims.AuthorizeAnyScope(
                                       currentUser,
                                       [AppPermissions.ReimbursementsRead, AppPermissions.ReimbursementsApprove],
                                       true,
                                       true,
                                       includeApprovals: true)
                                   .AsNoTracking()
                                   .Include(c => c.Employee).ThenInclude(e => e.ProfileImage)
                                   .Include(c => c.Employee).ThenInclude(e => e.User)
                                   .Include(c => c.Employee).ThenInclude(e => e.Branch)
                                   .Include(c => c.Employee).ThenInclude(e => e.Department)
                                   .Include(c => c.ReimbursementComponent)
                                   .Include(c => c.ProofFile)
                                   .FirstOrDefaultAsync(c => c.Id == req.Id && c.OrganizationId == organizationId, ct);

        if (claim == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        // Access Control
        var response = new ReimbursementClaimResponse
        {
            DeletedAt = claim.DeletedAt,
            Id = claim.Id,
            EmployeeId = claim.EmployeeId,
            EmployeeCode = claim.Employee.EmployeeCode,
            EmployeeProfileImageUrl = storageService.GetPublicUrl(claim.Employee.ProfileImage?.ObjectKey),
            EmployeeName = claim.Employee.User.FirstName + " " + claim.Employee.User.LastName,
            BranchId = claim.BranchId,
            Currency = await dbContext.Branches.Where(b => b.Id == claim.BranchId)
                                      .Select(b => b.Currency).FirstOrDefaultAsync(ct) ??
                       CurrencyCode.XXX,
            BranchName = claim.BranchName,
            DepartmentId = claim.DepartmentId,
            DepartmentName = claim.DepartmentName,
            ReimbursementComponentId = claim.ReimbursementComponentId,
            ReimbursementComponentName = claim.ReimbursementComponent.DisplayName,
            ClaimNumber = claim.ClaimNumber,
            ClaimDate = claim.ClaimDate,
            ClaimedAmount = claim.ClaimedAmount, ReservedAmount = claim.ReservedAmount,
            ApprovedAmount = claim.ApprovedAmount,
            Description = claim.Description,
            Status = claim.Status,
            RejectedReason = claim.RejectedReason,
            ProofFileId = claim.ProofFileId,
            ProofFileName = claim.ProofFile?.Name,
            ConcurrencyToken = claim.xmin.ToString()
        };

        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, response), ct);
    }
}