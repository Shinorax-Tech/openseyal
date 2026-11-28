using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Domain.Services.Approvals;
using Seyal.Features.Approvals;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Payroll.ReimbursementClaims;

public class CreateMyReimbursementClaimEndpoint(AppDbContext dbContext,
                                                ICurrentUserService currentUser,
                                                TimeProvider timeProvider,
                                                ApprovalWorkflow approvalWorkflow,
                                                IStorageService storageService)
    : Endpoint<CreateMyReimbursementClaimRequest, ReimbursementClaimResponse, CreateMyReimbursementClaimMapper>
{
    public override void Configure()
    {
        Post("me");
        Group<ReimbursementClaimGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CreateMyReimbursementClaimRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        var component = await ReimbursementClaimQueries.ClaimableComponents(dbContext, organizationId)
                                                       .FirstOrDefaultAsync(
                                                           c => c.Id == req.ReimbursementComponentId,
                                                           ct);

        if (component == null)
            throw new ApiException(400, "Invalid or inactive reimbursement component.", "ReimbursementComponentId");

        if (req.ProofFileId.HasValue)
        {
            var validFile = await dbContext.Files
                                           .AnyAsync(
                                               f => f.Id == req.ProofFileId &&
                                                    f.OrganizationId == organizationId &&
                                                    f.EmployeeId == employeeId &&
                                                    f.Purpose == FilePurpose.ReimbursementProof,
                                               ct);

            if (!validFile)
            {
                throw new ApiException(
                    400,
                    "Invalid proof file, missing ownership, or incorrect file purpose.",
                    "ProofFileId");
            }
        }

        // Auto-generate unique Claim Number
        var claimNumber =
            $"RC-{timeProvider.GetUtcNow().UtcDateTime:yyyyMMdd}-{Guid.NewGuid().ToString()[..6].ToUpper(CultureInfo.InvariantCulture)}";

        var claim = Map.ToEntity(req, organizationId, employeeId, claimNumber);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        await dbContext.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Employees\" WHERE \"OrganizationId\" = {organizationId} AND \"Id\" = {employeeId} FOR UPDATE",
            ct);
        dbContext.ReimbursementClaims.Add(claim);
        await approvalWorkflow.SubmitAsync(claim, ct);
        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        if (claim.Status == RequestStatus.Pending)
        {
            await new ReimbursementSubmittedEvent
            {
                OrganizationId = claim.OrganizationId,
                BranchId = claim.BranchId,
                EmployeeId = claim.EmployeeId,
                ClaimId = claim.Id,
                ClaimedAmount = claim.ClaimedAmount,
                ComponentName = component.DisplayName
            }.PublishAsync(Mode.WaitForNone, CancellationToken.None);
        }

        if (claim.Status == RequestStatus.Approved)
            await ApprovalWorkflow.PublishAsync(claim);

        // Fetch back for hydration
        var hydrated = await dbContext.ReimbursementClaims.AuthorizeScope(
                                          currentUser,
                                          "",
                                          true)
                                      .Include(c => c.Employee).ThenInclude(e => e.ProfileImage)
                                      .Include(c => c.Employee).ThenInclude(e => e.User)
                                      .Include(c => c.Employee).ThenInclude(e => e.Branch)
                                      .Include(c => c.Employee).ThenInclude(e => e.Department)
                                      .Include(c => c.ProofFile)
                                      .AsNoTracking()
                                      .FirstAsync(c => c.Id == claim.Id, ct);

        var response = Map.FromHydratedEntity(
            hydrated,
            component.DisplayName,
            storageService.GetPublicUrl(hydrated.Employee.ProfileImage?.ObjectKey));
        response.Currency = await dbContext.Branches.Where(b => b.Id == hydrated.BranchId)
                                           .Select(b => b.Currency).FirstOrDefaultAsync(ct) ??
                            CurrencyCode.XXX;

        await ApprovalResponseQueries.PopulateAsync(HttpContext, response);
        await Send.CreatedAtAsync<GetReimbursementClaimEndpoint>(new { id = claim.Id }, response, cancellation: ct);
    }
}

public sealed class
    CreateMyReimbursementClaimMapper : Mapper<CreateMyReimbursementClaimRequest, ReimbursementClaimResponse,
    ReimbursementClaim>
{
    public ReimbursementClaim ToEntity(CreateMyReimbursementClaimRequest r,
                                       Guid organizationId,
                                       Guid employeeId,
                                       string claimNumber)
        => new()
        {
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            ReimbursementComponentId = r.ReimbursementComponentId,
            ClaimNumber = claimNumber,
            ClaimDate = r.ClaimDate,
            ClaimedAmount = r.ClaimedAmount,
            ApprovedAmount = 0m,
            Description = r.Description,
            ProofFileId = r.ProofFileId,
            Status = RequestStatus.Pending
        };

    public ReimbursementClaimResponse FromHydratedEntity(ReimbursementClaim hydrated,
                                                         string componentDisplayName,
                                                         string? profileImageUrl)
        => new()
        {
            DeletedAt = hydrated.DeletedAt,
            Id = hydrated.Id,
            EmployeeId = hydrated.EmployeeId,
            EmployeeCode = hydrated.Employee.EmployeeCode,
            EmployeeProfileImageUrl = profileImageUrl,
            EmployeeName = hydrated.Employee.User is { } u
                               ? $"{u.FirstName} {u.LastName}"
                               : string.Empty,
            BranchId = hydrated.BranchId,
            BranchName = hydrated.BranchName,
            DepartmentId = hydrated.DepartmentId,
            DepartmentName = hydrated.DepartmentName,
            ReimbursementComponentId = hydrated.ReimbursementComponentId,
            ReimbursementComponentName = componentDisplayName,
            ClaimNumber = hydrated.ClaimNumber,
            ClaimDate = hydrated.ClaimDate,
            ClaimedAmount = hydrated.ClaimedAmount, ReservedAmount = hydrated.ReservedAmount,
            ApprovedAmount = hydrated.ApprovedAmount,
            Description = hydrated.Description,
            Status = hydrated.Status,
            RejectedReason = hydrated.RejectedReason,
            ProofFileId = hydrated.ProofFileId,
            ProofFileName = hydrated.ProofFile?.Name,
            ConcurrencyToken = hydrated.xmin.ToString()
        };
}