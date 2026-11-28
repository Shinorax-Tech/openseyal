using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Files.Attachments;

public sealed record EmployeeDocumentChecklistItem(RequirementResponse Requirement,
                                                   FileResponse? CurrentUpload,
                                                   bool CanUpload,
                                                   bool MeetsCurrentConstraints);

internal static class EmployeeDocumentChecklist
{
    public static async Task<List<EmployeeDocumentChecklistItem>> LoadAsync(AppDbContext db,
                                                                            ICurrentUserService user,
                                                                            IEmployeeAssignmentService assignments,
                                                                            Guid employeeId,
                                                                            CancellationToken ct)
    {
        var self = user.EmployeeId == employeeId;
        var query = db.Employees.AsNoTracking();

        if (!self)
        {
            if (!user.HasPermission(AppPermissions.EmployeesRead) &&
                !user.HasPermission(AppPermissions.EmployeesManage))
                throw new ApiException(403, "Employee read or management permission is required.");

            query = query.AuthorizeAnyScope(user, [AppPermissions.EmployeesRead, AppPermissions.EmployeesManage]);
        }

        if (!await query.AnyAsync(e => e.Id == employeeId, ct))
            throw new ApiException(404, "Employee not found.");

        var canUpload = self ||
                        (user.HasPermission(AppPermissions.EmployeesManage) &&
                         await db.Employees.AuthorizeScope(user, AppPermissions.EmployeesManage)
                                 .AnyAsync(e => e.Id == employeeId, ct));
        var assignment =
            await assignments.ResolveForOnboardingAsync(user.OrganizationId!.Value, employeeId, user.ScopeDate, ct) ??
            throw new ApiException(409, "A branch assignment is required to list employee documents.");
        var requirements = await BranchDocumentRules.ResolveAsync(db, assignment.BranchId, ct);
        var files = await db.Files.AsNoTracking().Where(f => f.EmployeeId == employeeId && f.RequirementId != null)
                            .ToListAsync(ct);
        var map = new VerifyDocumentMapper();
        var projection = RequirementResponse.Projection.Compile();

        return requirements.Select(r =>
        {
            var file = files.SingleOrDefault(f => f.RequirementId == r.Id);
            var compatible = file != null &&
                             file.SizeInBytes <= r.MaxFileSizeMb * 1024L * 1024 &&
                             ((file.FileType == FileType.Pdf && r.AllowedFileTypes.HasFlag(CandidateFileFormats.Pdf)) ||
                              (file.FileType == FileType.Image &&
                               r.AllowedFileTypes.HasFlag(CandidateFileFormats.Image)));

            return new EmployeeDocumentChecklistItem(
                projection(r),
                file == null ? null : map.FromEntity(file),
                canUpload && (file == null || file.VerificationStatus == VerificationStatus.Rejected),
                compatible);
        }).ToList();
    }
}