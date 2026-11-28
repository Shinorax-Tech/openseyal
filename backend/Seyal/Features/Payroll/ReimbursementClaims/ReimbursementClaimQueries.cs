using Seyal.Data;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.ReimbursementClaims;

internal static class ReimbursementClaimQueries
{
    internal static IQueryable<ReimbursementComponent> ClaimableComponents(AppDbContext db, Guid organizationId)
        => db.ReimbursementComponents.Where(c
            => c.OrganizationId == organizationId && c.Status == ComponentStatus.Active);

    public static IQueryable<ReimbursementClaimResponse> Project(this IQueryable<ReimbursementClaim> query,
                                                                 AppDbContext dbContext,
                                                                 string cdnPrefix)
        => query.LeftJoin(
            dbContext.Branches,
            c => new { c.BranchId, c.OrganizationId },
            b => new { BranchId = b.Id, b.OrganizationId },
            (c, branch) => new ReimbursementClaimResponse
            {
                DeletedAt = c.DeletedAt,
                Id = c.Id,
                EmployeeId = c.EmployeeId,
                EmployeeCode = c.Employee.EmployeeCode,
                EmployeeProfileImageUrl =
                    c.Employee.ProfileImage != null
                        ? cdnPrefix + c.Employee.ProfileImage.ObjectKey
                        : null,
                EmployeeName = c.Employee.User.FirstName + " " + c.Employee.User.LastName,
                BranchId = c.BranchId,
                Currency = branch != null ? branch.Currency ?? CurrencyCode.XXX : CurrencyCode.XXX,
                BranchName = c.BranchName,
                DepartmentId = c.DepartmentId,
                DepartmentName = c.DepartmentName,
                ReimbursementComponentId = c.ReimbursementComponentId,
                ReimbursementComponentName = c.ReimbursementComponent.DisplayName,
                ClaimNumber = c.ClaimNumber,
                ClaimDate = c.ClaimDate,
                ClaimedAmount = c.ClaimedAmount, ReservedAmount = c.ReservedAmount,
                ApprovedAmount = c.ApprovedAmount,
                Description = c.Description,
                Status = c.Status,
                RejectedReason = c.RejectedReason,
                ProofFileId = c.ProofFileId,
                ProofFileName = c.ProofFile != null ? c.ProofFile.Name : null,
                ConcurrencyToken = c.xmin.ToString()
            });
}