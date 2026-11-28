using Seyal.Data;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Domain.Services.Approvals;
using Seyal.Features.Approvals;
using Seyal.Features.Common;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Payroll.ReimbursementClaims;

public class UpdateMyReimbursementClaimEndpoint(AppDbContext sourceContext,
                                                ICurrentUserService currentUser,
                                                ITimezoneService timezoneService,
                                                ITimesheetEvaluationService timesheetEvaluationService,
                                                IStorageService storageService)
    : Endpoint<UpdateMyReimbursementClaimRequest, ReimbursementClaimResponse, UpdateMyReimbursementClaimMapper>
{
    public override void Configure()
    {
        Patch("me/{id}");
        Group<ReimbursementClaimGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(UpdateMyReimbursementClaimRequest req, CancellationToken ct)
    {
        // Failed submissions must not leave released holds or replacement rounds in the request's scoped tracker.
        await using var dbContext = BatchSaveHelper.CreateItemContext(sourceContext);
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        await dbContext.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Employees\" WHERE \"OrganizationId\" = {organizationId} AND \"Id\" = {employeeId} FOR UPDATE",
            ct);
        var claim = await dbContext.ReimbursementClaims.AuthorizeScope(currentUser, "", true)
                                   .Include(c => c.Employee).ThenInclude(e => e.ProfileImage)
                                   .Include(c => c.Employee).ThenInclude(e => e.User)
                                   .Include(c => c.Employee).ThenInclude(e => e.Branch)
                                   .Include(c => c.Employee).ThenInclude(e => e.Department)
                                   .Include(c => c.ReimbursementComponent)
                                   .Include(c => c.ProofFile)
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

        if (claim.Status != RequestStatus.Pending)
            throw new ApiException(409, $"Cannot modify a claim that is currently {claim.Status}.");

        dbContext.RequireVersion(claim, req.IfMatch);

        if (req.ReimbursementComponentId != claim.ReimbursementComponentId)
        {
            var componentExists = await ReimbursementClaimQueries.ClaimableComponents(dbContext, organizationId)
                                                                 .AnyAsync(
                                                                     c => c.Id == req.ReimbursementComponentId,
                                                                     ct);

            if (!componentExists)
                throw new ApiException(400, "Invalid or inactive reimbursement component.", "ReimbursementComponentId");
        }

        if (req.ProofFileId.HasValue && req.ProofFileId != claim.ProofFileId)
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

        await ReimbursementReservations.ReleaseAsync(dbContext, claim, ct);
        claim.ReservationBalance = null;
        claim.ReservationBalanceId = null;
        Map.UpdateEntity(req, claim);
        await new ApprovalWorkflow(
                dbContext,
                currentUser,
                dbContext.Clock,
                timezoneService,
                new AttendanceTimesheetSyncService(
                    dbContext,
                    new EmployeeAssignmentService(dbContext, dbContext.Clock),
                    timesheetEvaluationService))
            .SubmitAsync(claim, ct);

        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var response = Map.FromEntity(claim, storageService.GetPublicUrl(claim.Employee.ProfileImage?.ObjectKey));
        response.Currency = await dbContext.Branches.Where(b => b.Id == claim.BranchId)
                                           .Select(b => b.Currency).FirstOrDefaultAsync(ct) ??
                            CurrencyCode.XXX;
        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, response), ct);
    }
}

public sealed class
    UpdateMyReimbursementClaimMapper : Mapper<UpdateMyReimbursementClaimRequest, ReimbursementClaimResponse,
    ReimbursementClaim>
{
    public override ReimbursementClaim UpdateEntity(UpdateMyReimbursementClaimRequest r, ReimbursementClaim claim)
    {
        claim.ReimbursementComponentId = r.ReimbursementComponentId;
        claim.ClaimDate = r.ClaimDate;
        claim.ClaimedAmount = r.ClaimedAmount;
        claim.Description = r.Description;
        claim.ProofFileId = r.ProofFileId;

        return claim;
    }

    public ReimbursementClaimResponse FromEntity(ReimbursementClaim e, string? profileImageUrl)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            EmployeeId = e.EmployeeId,
            EmployeeCode = e.Employee.EmployeeCode,
            EmployeeProfileImageUrl = profileImageUrl,
            EmployeeName = e.Employee.User is { } user ? user.FirstName + " " + user.LastName : string.Empty,
            BranchId = e.BranchId,
            BranchName = e.BranchName,
            DepartmentId = e.DepartmentId,
            DepartmentName = e.DepartmentName,
            ReimbursementComponentId = e.ReimbursementComponentId,
            ReimbursementComponentName = e.ReimbursementComponent.DisplayName,
            ClaimNumber = e.ClaimNumber,
            ClaimDate = e.ClaimDate,
            ClaimedAmount = e.ClaimedAmount, ReservedAmount = e.ReservedAmount,
            ApprovedAmount = e.ApprovedAmount,
            Description = e.Description,
            Status = e.Status,
            RejectedReason = e.RejectedReason,
            ProofFileId = e.ProofFileId,
            ProofFileName = e.ProofFile?.Name,
            ConcurrencyToken = e.xmin.ToString()
        };
}