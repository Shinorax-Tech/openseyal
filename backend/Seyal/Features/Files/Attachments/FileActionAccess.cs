using System.Security.Claims;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;
using File = Seyal.Domain.Entities.File;

namespace Seyal.Features.Files.Attachments;

internal sealed record FileActionDenial(FileActionDenialCode Code,
                                        int Status,
                                        string Message,
                                        string? BatchMessage = null);

internal sealed record FileActionState
{
    public Guid Id { get; init; }
    public DateTime? DeletedAt { get; init; }
    public FilePurpose Purpose { get; init; }
    public VerificationStatus VerificationStatus { get; init; }
    public Guid? UploadedById { get; init; }
    public bool InMutationScope { get; init; }
    public bool ReimbursementLocked { get; init; }
    public bool LeaveLocked { get; init; }
    public bool TaxLocked { get; init; }

    public FileActionState WithFile(File file)
        => this with
        {
            DeletedAt = file.DeletedAt, Purpose = file.Purpose,
            VerificationStatus = file.VerificationStatus, UploadedById = file.UploadedById
        };
}

internal static class FileActionAccess
{
    public static Task<Dictionary<Guid, FileActionState>> LoadAsync(AppDbContext db,
                                                                    ICurrentUserService user,
                                                                    IEnumerable<Guid> fileIds,
                                                                    CancellationToken ct)
    {
        var ids = fileIds.Distinct().ToArray();
        var mutable = db.Files.ScopeFiles(db, user, true).Select(f => f.Id);

        return db.Files.Where(f => ids.Contains(f.Id)).Select(f => new FileActionState
        {
            Id = f.Id, DeletedAt = f.DeletedAt, Purpose = f.Purpose, VerificationStatus = f.VerificationStatus,
            UploadedById = f.UploadedById, InMutationScope = mutable.Contains(f.Id),
            ReimbursementLocked =
                db.ReimbursementClaims.Any(r => r.ProofFileId == f.Id && r.Status != RequestStatus.Pending),
            LeaveLocked = db.LeaveRequests.Any(r => r.ProofId == f.Id && r.Status != RequestStatus.Pending),
            TaxLocked = db.InvestmentDeclarationItems.Any(i => i.ProofFileId == f.Id &&
                                                               (i.InvestmentDeclaration.Status ==
                                                                InvestmentDeclarationStatus.Submitted ||
                                                                i.InvestmentDeclaration.Status ==
                                                                InvestmentDeclarationStatus.Reviewed))
        }).ToDictionaryAsync(f => f.Id, ct);
    }

    public static FileActionDenial? VerificationDenial(FileActionState state,
                                                       ICurrentUserService user,
                                                       VerificationStatus target,
                                                       ClaimsPrincipal? principal = null)
    {
        if (state.DeletedAt.HasValue)
            return new(FileActionDenialCode.RecordDeleted, 404, "Not found.");

        if (!user.EmployeeId.HasValue || !HasPermission(user, principal, AppPermissions.EmployeesManage))
        {
            return new(
                FileActionDenialCode.EmployeesManageRequired,
                403,
                "Employee management permission is required.");
        }

        if (!state.InMutationScope)
            return new(FileActionDenialCode.FileOutsideMutationScope, 404, "Not found.");

        if (!DocumentPurposes.EmployeeDocuments.Contains(state.Purpose))
        {
            return new(
                FileActionDenialCode.FilePurposeNotVerifiable,
                409,
                $"Documents with purpose '{state.Purpose}' cannot be verified via this endpoint. They must be processed through their respective modules.",
                $"Documents with purpose '{state.Purpose}' cannot be verified via this endpoint.");
        }

        if (state.VerificationStatus == target)
        {
            return new(
                target == VerificationStatus.Verified
                    ? FileActionDenialCode.FileAlreadyVerified
                    : FileActionDenialCode.FileAlreadyRejected,
                409,
                $"This document is already marked as {target}.",
                $"Already marked as {target}.");
        }

        return null;
    }

    public static FileActionDenial? DeletionDenial(FileActionState state,
                                                   ICurrentUserService user,
                                                   ClaimsPrincipal? principal = null)
    {
        if (state.DeletedAt.HasValue)
            return new(FileActionDenialCode.RecordDeleted, 404, "Not found.");
        if (!user.EmployeeId.HasValue || !state.InMutationScope)
            return new(FileActionDenialCode.FileOutsideMutationScope, 404, "Not found.");

        var manage = HasManagePermission(user, principal, state.Purpose);

        if (state.UploadedById != user.EmployeeId && !manage)
            return new(FileActionDenialCode.FileDeleteForbidden, 403, "Forbidden to delete this file.");

        if (!manage && state.VerificationStatus != VerificationStatus.Unverified)
        {
            return new(
                FileActionDenialCode.FileAlreadyProcessed,
                409,
                "Cannot delete this file because it has already been processed by HR.",
                "Cannot delete document that has been processed by HR.");
        }

        if (state.Purpose == FilePurpose.ReimbursementProof && state.ReimbursementLocked)
        {
            return new(
                FileActionDenialCode.ProcessedReimbursementProof,
                409,
                "Cannot delete this file because it is linked to a processed reimbursement.",
                "Cannot delete proof attached to a processed reimbursement.");
        }

        if (state.Purpose == FilePurpose.LeaveProof && state.LeaveLocked)
        {
            return new(
                FileActionDenialCode.ProcessedLeaveProof,
                409,
                "Cannot delete this file because it is linked to a processed leave request.",
                "Cannot delete proof attached to a processed leave request.");
        }

        if (state.Purpose == FilePurpose.TaxProof && state.TaxLocked)
        {
            return new(
                FileActionDenialCode.SubmittedTaxProof,
                409,
                "Cannot delete this file because it is linked to a submitted or reviewed tax declaration.",
                "Cannot delete proof attached to a submitted or reviewed tax declaration.");
        }

        return null;
    }

    private static bool HasManagePermission(ICurrentUserService user, ClaimsPrincipal? principal, FilePurpose purpose)
        => purpose switch
        {
            FilePurpose.ReimbursementProof => HasPermission(user, principal, AppPermissions.ReimbursementsManage),
            FilePurpose.LeaveProof => HasPermission(user, principal, AppPermissions.LeavesManage),
            FilePurpose.Payslip => HasPermission(user, principal, AppPermissions.PayrollManage),
            FilePurpose.TaxProof => HasPermission(user, principal, AppPermissions.TaxDeclarationsApprove) ||
                                    HasPermission(user, principal, AppPermissions.PayrollManage),
            _ => HasPermission(user, principal, AppPermissions.EmployeesManage)
        };

    private static bool HasPermission(ICurrentUserService user, ClaimsPrincipal? principal, string permission)
        => principal?.HasClaim("permissions", permission) ?? user.HasPermission(permission);

    public static async Task PopulateAsync(AppDbContext db,
                                           ICurrentUserService user,
                                           IEnumerable<FileResponse> responses,
                                           CancellationToken ct,
                                           ClaimsPrincipal? principal = null)
    {
        var rows = responses.ToList();

        if (rows.Count == 0)
            return;

        var states = await LoadAsync(db, user, rows.Select(r => r.Id), ct);

        foreach (var row in rows)
        {
            var state = states.GetValueOrDefault(row.Id) ??
                        new FileActionState
                        {
                            Id = row.Id, DeletedAt = row.DeletedAt, Purpose = row.Purpose,
                            VerificationStatus = row.VerificationStatus, UploadedById = row.UploadedById
                        };
            row.VerifyDenialReason = VerificationDenial(state, user, VerificationStatus.Verified, principal)?.Code;
            row.RejectDenialReason = VerificationDenial(state, user, VerificationStatus.Rejected, principal)?.Code;
            row.DeleteDenialReason = DeletionDenial(state, user, principal)?.Code;
            row.CanVerify = row.VerifyDenialReason == null;
            row.CanReject = row.RejectDenialReason == null;
            row.CanDelete = row.DeleteDenialReason == null;
        }
    }
}