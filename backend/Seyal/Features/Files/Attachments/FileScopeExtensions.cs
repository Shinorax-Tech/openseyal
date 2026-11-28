using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;
using File = Seyal.Domain.Entities.File;

namespace Seyal.Features.Files.Attachments;

public static class FileScopeExtensions
{
    public static IQueryable<File> ScopeFiles(this IQueryable<File> query,
                                              AppDbContext db,
                                              ICurrentUserService user,
                                              bool mutation = false)
    {
        var actor = user.EmployeeId;
        var employeeDocumentPurposes = DocumentPurposes.EmployeeDocuments.ToArray();
        var canReadDirectReports = !mutation &&
                                   (user.GetScope(AppPermissions.EmployeesRead).AllowsDirectReportsOnly ||
                                    user.GetScope(AppPermissions.EmployeesManage).AllowsDirectReportsOnly);
        var profile = Combine(
            user,
            mutation
                ? [AppPermissions.EmployeesManage]
                : [AppPermissions.EmployeesRead, AppPermissions.EmployeesManage]);
        var leave = Combine(
            user,
            mutation ? [AppPermissions.LeavesManage] : [AppPermissions.LeavesRead, AppPermissions.LeavesManage]);
        var reimbursement = Combine(
            user,
            mutation
                ? [AppPermissions.ReimbursementsManage]
                : [AppPermissions.ReimbursementsRead, AppPermissions.ReimbursementsManage]);
        var payroll = Combine(
            user,
            mutation ? [AppPermissions.PayrollManage] : [AppPermissions.PayrollRead, AppPermissions.PayrollManage]);
        var tax = Combine(
            user,
            mutation
                ? [AppPermissions.TaxDeclarationsApprove, AppPermissions.PayrollManage]
                : [AppPermissions.PayrollRead, AppPermissions.TaxDeclarationsApprove, AppPermissions.PayrollManage]);
        var visibleLeave = db.LeaveRequests.AuthorizeScope(
            user,
            mutation ? AppPermissions.LeavesManage : AppPermissions.LeavesRead,
            true,
            !mutation,
            includeApprovals: !mutation);
        var visibleClaims = db.ReimbursementClaims.AuthorizeScope(
            user,
            mutation ? AppPermissions.ReimbursementsManage : AppPermissions.ReimbursementsRead,
            true,
            includeApprovals: !mutation);
        var visibleDeclarations = db.InvestmentDeclarations.AuthorizeAnyScope(
            user,
            mutation
                ? [AppPermissions.TaxDeclarationsApprove, AppPermissions.PayrollManage]
                : [AppPermissions.PayrollRead, AppPermissions.TaxDeclarationsApprove, AppPermissions.PayrollManage],
            true);

        return query.Where(f =>
            (actor.HasValue && (f.EmployeeId == actor || (f.EmployeeId == null && f.UploadedById == actor))) ||
            (canReadDirectReports &&
             actor.HasValue &&
             employeeDocumentPurposes.Contains(f.Purpose) &&
             f.VerificationStatus == VerificationStatus.Verified &&
             f.Employee != null &&
             f.Employee.Supervisors.Any(s => s.SupervisorId == actor.Value)) ||
            (f.Purpose == FilePurpose.LeaveProof &&
             (visibleLeave.Any(r => r.ProofId == f.Id) ||
              (!db.LeaveRequests.Any(r => r.ProofId == f.Id) &&
               (leave.Global || (f.BranchId != null && leave.Branches.Contains(f.BranchId.Value)))))) ||
            (f.Purpose == FilePurpose.ReimbursementProof &&
             (visibleClaims.Any(r => r.ProofFileId == f.Id) ||
              (!db.ReimbursementClaims.Any(r => r.ProofFileId == f.Id) &&
               (reimbursement.Global || (f.BranchId != null && reimbursement.Branches.Contains(f.BranchId.Value)))))) ||
            (f.Purpose == FilePurpose.Payslip &&
             (payroll.Global || (f.BranchId != null && payroll.Branches.Contains(f.BranchId.Value)))) ||
            (f.Purpose == FilePurpose.TaxProof &&
             (visibleDeclarations.Any(d => d.Items.Any(i => i.ProofFileId == f.Id)) ||
              (!db.InvestmentDeclarations.Any(d => d.Items.Any(i => i.ProofFileId == f.Id)) &&
               (tax.Global || (f.BranchId != null && tax.Branches.Contains(f.BranchId.Value)))))) ||
            (f.Purpose != FilePurpose.LeaveProof &&
             f.Purpose != FilePurpose.ReimbursementProof &&
             f.Purpose != FilePurpose.Payslip &&
             f.Purpose != FilePurpose.TaxProof &&
             (profile.Global || (f.BranchId != null && profile.Branches.Contains(f.BranchId.Value)))));
    }

    private static (bool Global, Guid[] Branches) Combine(ICurrentUserService user, string[] permissions)
    {
        var scopes = permissions.Select(user.GetScope).ToArray();

        return (scopes.Any(s => s.IsGlobal), scopes.SelectMany(s => s.AllowedBranchIds).Distinct().ToArray());
    }
}