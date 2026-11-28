using System.Net.Mail;
using System.Text.Json;
using Microsoft.EntityFrameworkCore.Storage;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Invitations;
using Seyal.Features.Files.Attachments;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class OnboardingStore(AppDbContext db, ICurrentUserService actor, TimeProvider clock)
{
    public async Task<IDbContextTransaction> BeginAsync(CancellationToken ct)
    {
        var tx = await db.Database.BeginTransactionAsync(ct);

        try
        {
            return tx;
        }
        catch
        {
            await tx.DisposeAsync();

            throw;
        }
    }

    public static void CheckVersion(BaseEntity entity, string ifMatch)
    {
        if (string.IsNullOrWhiteSpace(ifMatch))
            throw new ApiException(428, "If-Match is required.");
        if (!ConcurrencyTokenHelper.TryParseHeader(ifMatch, out var value))
            throw new ApiException(400, "Invalid If-Match.");
        if (entity.xmin != value)
            throw new ApiException(412, "The resource has changed.");
    }

    public async Task<CandidateOnboarding> LoadAsync(Guid id,
                                                     string? ifMatch,
                                                     CancellationToken ct,
                                                     bool portal = false)
    {
        if (ifMatch != null)
        {
            await db.Database.ExecuteSqlAsync(
                $"SELECT 1 FROM \"CandidateOnboardings\" WHERE \"Id\" = {id} AND \"OrganizationId\" = {db.CurrentOrganizationId} FOR UPDATE",
                ct);
        }
        var q = db.CandidateOnboardings.AsQueryable();
        if (!portal)
            q = q.AuthorizeScope(actor, AppPermissions.EmployeesManage);
        var c = await q.SingleOrDefaultAsync(x => x.Id == id, ct) ??
                throw new ApiException(404, "Candidate not found.");
        if (ifMatch != null)
            CheckVersion(c, ifMatch);

        return c;
    }

    public async Task ValidateBranchAsync(Guid? branch, string permission, CancellationToken ct)
    {
        actor.EnsureScope(permission, branch);

        if (branch.HasValue && !await db.Branches.AnyAsync(x => x.Id == branch, ct))
            throw new ApiException(400, "Invalid branch.");
    }

    public Task<List<BranchDocumentRequirement>> RequirementsAsync(CandidateOnboarding c, CancellationToken ct)
        => BranchDocumentRules.ResolveAsync(db, c.BranchId, ct);

    public async Task<bool> VerifiedAsync(CandidateOnboarding c, CancellationToken ct)
    {
        var requirements = await RequirementsAsync(c, ct);
        var docs = await db.CandidateDocuments.Include(x => x.File)
                           .Where(x => x.CandidateOnboardingId == c.Id && x.IsCurrent)
                           .ToListAsync(ct);

        return requirements.Where(x => x.IsMandatory)
                           .All(r => docs.Any(d => Matches(d, r) && d.Status == CandidateDocumentStatus.Verified));
    }

    public static bool Matches(CandidateDocument d, BranchDocumentRequirement r)
        => d.RequirementId == r.Id &&
           d.File is { DeletedAt: null } &&
           d.File.SizeInBytes <= r.MaxFileSizeMb * 1024L * 1024 &&
           ((d.File.FileType == FileType.Pdf && r.AllowedFileTypes.HasFlag(CandidateFileFormats.Pdf)) ||
            (d.File.FileType == FileType.Image && r.AllowedFileTypes.HasFlag(CandidateFileFormats.Image)));

    public async Task ReconcileAsync(CandidateOnboarding c, CancellationToken ct)
    {
        if (c.ConversionStatus != ConversionStatus.None ||
            c.Status is CandidateStatus.Draft or
                        CandidateStatus.OfferSent or
                        CandidateStatus.OfferRevoked or
                        CandidateStatus.Onboarded)
            return;

        if (!await VerifiedAsync(c, ct))
        {
            if (c.Status is CandidateStatus.DocumentsVerified or CandidateStatus.JoiningLetterSent)
                c.Status = CandidateStatus.UnderReview;
        }
        else if (c is
                 {
                     DetailsSubmittedAt: not null,
                     Status: CandidateStatus.DetailsSubmitted or CandidateStatus.UnderReview
                 })
            c.Status = CandidateStatus.DocumentsVerified;
    }

    public static bool CanEdit(CandidateOnboarding c)
        => c is
        {
            ConversionStatus: ConversionStatus.None,
            Status: CandidateStatus.OfferAccepted or
                    CandidateStatus.DetailsSubmitted or
                    CandidateStatus.UnderReview
        };

    public static void RequireEditable(CandidateOnboarding c)
    {
        if (!CanEdit(c))
            throw new ApiException(409, "Candidate collection is not open.");
    }

    public static void ValidateDetails(CandidateDetails d, DateOnly today, bool complete)
    {
        var strings = typeof(CandidateDetails).GetProperties().Where(p => p.PropertyType == typeof(string))
                                              .Select(p => (string?)p.GetValue(d)).ToArray();

        if (strings.Any(x => x == null || x.Length > 256) ||
            (d.DateOfBirth.HasValue && (d.DateOfBirth.Value >= today || d.DateOfBirth.Value < today.AddYears(-120))))
            throw new ApiException(400, "Invalid personal details or field length (maximum 256 characters).");

        if (complete && (!d.DateOfBirth.HasValue || strings.Any(string.IsNullOrWhiteSpace)))
        {
            throw new ApiException(
                400,
                "Complete all personal, emergency contact, address and bank fields before submission.");
        }
    }

    public async Task PopulateAsync(CandidateOnboarding c, CandidateInput input, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(input.FirstName) ||
            input.FirstName.Length > 200 ||
            string.IsNullOrWhiteSpace(input.LastName) ||
            input.LastName.Length > 200 ||
            input.Email.Length > 320 ||
            !MailAddress.TryCreate(input.Email.Trim(), out var email) ||
            email.Address != input.Email.Trim() ||
            string.IsNullOrWhiteSpace(input.Phone) ||
            input.Phone.Length > 50 ||
            input.ProposedJoiningDate == default ||
            input.CustomEmployeeCode?.Length > 64)
        {
            throw new ApiException(
                400,
                "Provide valid candidate identity, phone, assignment, joining date and compensation inputs.");
        }

        var a = input.InitialAssignment;
        c.FirstName = input.FirstName.Trim();
        c.LastName = input.LastName.Trim();
        c.Email = input.Email.Trim();
        c.Phone = input.Phone.Trim();
        c.BranchId = a.BranchId;
        c.DepartmentId = a.DepartmentId;
        c.DesignationId = a.DesignationId;
        c.ShiftId = a.ShiftId;
        c.WorkWeekProfileId = a.WorkWeekProfileId;
        c.ProposedJoiningDate = input.ProposedJoiningDate;
        c.OfferedAnnualCtc = input.OfferedAnnualCtc;
        c.SalaryComponents = input.SalaryComponents;
        c.AdditionalSalaryLines = input.AdditionalSalaryLines;
        c.RoleAssignments = input.RoleAssignments;
        c.Supervisors = input.Supervisors;
        c.CustomEmployeeCode = input.CustomEmployeeCode;
        c.OfferTemplateId = input.OfferTemplateId;
        c.JoiningTemplateId = input.JoiningTemplateId;
        await OnboardingValidation.ValidateAsync(db, InvitationFor(c, actor.UserId!.Value), actor, ct);
    }

    public static Invitation InvitationFor(CandidateOnboarding c, Guid inviter)
        => new()
        {
            OrganizationId = c.OrganizationId, Email = c.Email, FirstName = c.FirstName, LastName = c.LastName,
            BranchId = c.BranchId, DepartmentId = c.DepartmentId, DesignationId = c.DesignationId,
            ShiftId = c.ShiftId, WorkWeekProfileId = c.WorkWeekProfileId, JoinedAt = c.ProposedJoiningDate,
            InvitedById = inviter, CustomEmployeeCode = c.CustomEmployeeCode,
            RoleAssignments = c.RoleAssignments.Select(x => new InvitationRole
            {
                OrganizationId = c.OrganizationId, RoleId = x.RoleId, BranchId = x.BranchId,
                DepartmentId = x.DepartmentId,
                DirectReportsOnly = x.DirectReportsOnly
            }).ToList(),
            Supervisors = c.Supervisors.Select(x => new InvitationSupervisor
                { OrganizationId = c.OrganizationId, SupervisorId = x.SupervisorId, Type = x.Type }).ToList(),
            Token = "pending", ExpiresAt = DateTime.SpecifyKind(DateTime.MaxValue, DateTimeKind.Utc)
        };

    public async Task<CandidateDetailResponse> DetailAsync(CandidateOnboarding c,
                                                           CancellationToken ct,
                                                           bool portal = false)
    {
        var effective = c.Handoff == null
                            ? await RequirementsAsync(c, ct)
                            : c.Handoff.Requirements.Select(r => new BranchDocumentRequirement
                            {
                                Id = r.Id, OrganizationId = c.OrganizationId, Name = r.Name,
                                IsMandatory = r.IsMandatory,
                                AllowedFileTypes = r.AllowedFileTypes, MaxFileSizeMb = r.MaxFileSizeMb
                            }).ToList();
        var documents = await db.CandidateDocuments.AsNoTracking().Include(x => x.File)
                                .Where(x => x.CandidateOnboardingId == c.Id)
                                .OrderBy(x => x.CreatedAt).ToListAsync(ct);
        var verified = effective.Where(x => x.IsMandatory).All(r
            => documents.Any(d => d.IsCurrent && Matches(d, r) && d.Status == CandidateDocumentStatus.Verified));
        var displayStatus = c.Status;
        if (c.ConversionStatus == ConversionStatus.None &&
            !verified &&
            displayStatus is CandidateStatus.DocumentsVerified or CandidateStatus.JoiningLetterSent)
            displayStatus = CandidateStatus.UnderReview;
        if (c.ConversionStatus == ConversionStatus.None &&
            verified &&
            c.DetailsSubmittedAt.HasValue &&
            displayStatus is CandidateStatus.DetailsSubmitted or CandidateStatus.UnderReview)
            displayStatus = CandidateStatus.DocumentsVerified;

        CandidateDocumentResponse Map(CandidateDocument d)
            => new(
                d.Id,
                d.RequirementId,
                d.File.RequirementName,
                d.FileId,
                d.File.Name,
                d.Status,
                d.RejectionReason,
                d.VerifiedById,
                d.VerifiedAt,
                d.IsCurrent,
                d.DeletedAt,
                d.xmin.ToString());

        var response = new CandidateDetailResponse
        {
            Id = c.Id, FirstName = c.FirstName, LastName = c.LastName, Email = c.Email, Phone = c.Phone,
            BranchName = await db.Branches.Where(x => x.Id == c.BranchId).Select(x => x.Name).SingleAsync(ct),
            InitialAssignment = new(
                c.BranchId!.Value,
                c.DepartmentId!.Value,
                c.DesignationId!.Value,
                c.ShiftId!.Value,
                c.WorkWeekProfileId!.Value),
            Details = c.Details, SalaryBreakdown = c.SalaryBreakdown, OfferedAnnualCtc = c.OfferedAnnualCtc,
            ProposedJoiningDate = c.ProposedJoiningDate, OfferTemplateId = c.OfferTemplateId,
            JoiningTemplateId = c.JoiningTemplateId,
            Status = displayStatus, ConversionStatus = c.ConversionStatus,
            CanEditDetails = c.ConversionStatus == ConversionStatus.None &&
                             displayStatus is CandidateStatus.OfferAccepted or
                                              CandidateStatus.DetailsSubmitted or
                                              CandidateStatus.UnderReview,
            MandatoryDocumentsVerified = verified, TokenExpiresAt = c.TokenExpiresAt,
            LastAccessedAt = await db.CandidatePortalActivities.Where(x => x.CandidateOnboardingId == c.Id)
                                     .Select(x => (DateTime?)x.LastAccessedAt).SingleOrDefaultAsync(ct),
            OfferSentAt = c.OfferSentAt, OfferAcceptedAt = c.OfferAcceptedAt, OfferRevokedAt = c.OfferRevokedAt,
            RevokeReason = c.RevokeReason,
            DetailsSubmittedAt = c.DetailsSubmittedAt, JoiningLetterSentAt = c.JoiningLetterSentAt,
            OnboardedAt = c.OnboardedAt,
            InvitationId = c.InvitationId, ConvertedEmployeeId = c.ConvertedEmployeeId, DeletedAt = c.DeletedAt,
            ConcurrencyToken = c.xmin.ToString(),
            Requirements = effective.Select(r => new CandidateRequirementResponse(
                                        new()
                                        {
                                            Id = r.Id, BranchId = r.BranchId, Name = r.Name,
                                            Description = r.Description,
                                            IsMandatory = r.IsMandatory, AllowedFileTypes = r.AllowedFileTypes,
                                            MaxFileSizeMb = r.MaxFileSizeMb,
                                            DeletedAt = r.DeletedAt, ConcurrencyToken = r.xmin.ToString()
                                        },
                                        documents.Where(d => d.IsCurrent && Matches(d, r)).Select(Map)
                                                 .SingleOrDefault(),
                                        c.ConversionStatus == ConversionStatus.None &&
                                        (displayStatus is CandidateStatus.OfferAccepted or
                                                          CandidateStatus.DetailsSubmitted or
                                                          CandidateStatus.UnderReview ||
                                         (displayStatus is CandidateStatus.DocumentsVerified or
                                                           CandidateStatus.JoiningLetterSent &&
                                          documents.Any(d
                                              => d.IsCurrent &&
                                                 d.RequirementId == r.Id &&
                                                 d.Status == CandidateDocumentStatus.Rejected)))))
                                    .ToList(),
            Documents = documents.Select(Map).ToList()
        };

        if (!portal)
        {
            response.RoleAssignments = c.RoleAssignments;
            response.Supervisors = c.Supervisors;
            response.CustomEmployeeCode = c.CustomEmployeeCode;
            response.Dispatches = await db.OnboardingDispatches.AsNoTracking()
                                          .Where(x => x.CandidateOnboardingId == c.Id)
                                          .Select(x => new DispatchResponse(
                                              x.Id,
                                              x.Kind,
                                              x.Attempts,
                                              x.CompletedAt,
                                              x.LastError)).ToListAsync(ct);
        }

        return response;
    }

    public IQueryable<CandidateSummaryResponse> Summaries(IQueryable<CandidateOnboarding> query)
        => query.Select(c => new
        {
            Candidate = c,
            Missing = db.BranchDocumentRequirements.Any(r => r.IsMandatory &&
                                                             (r.BranchId == c.BranchId ||
                                                              (r.BranchId == null &&
                                                               !db.BranchDocumentRequirements.Any(b
                                                                   => b.BranchId == c.BranchId))) &&
                                                             !db.CandidateDocuments.Any(d
                                                                 => d.CandidateOnboardingId == c.Id &&
                                                                    d.RequirementId == r.Id &&
                                                                    d.IsCurrent &&
                                                                    d.Status == CandidateDocumentStatus.Verified &&
                                                                    d.File.SizeInBytes <=
                                                                    r.MaxFileSizeMb * 1024L * 1024 &&
                                                                    ((d.File.FileType == FileType.Pdf &&
                                                                      (r.AllowedFileTypes & CandidateFileFormats.Pdf) !=
                                                                      0) ||
                                                                     (d.File.FileType == FileType.Image &&
                                                                      (r.AllowedFileTypes &
                                                                       CandidateFileFormats.Image) !=
                                                                      0))))
        }).Select(x => new CandidateSummaryResponse
        {
            Id = x.Candidate.Id, FirstName = x.Candidate.FirstName, LastName = x.Candidate.LastName,
            Email = x.Candidate.Email,
            BranchId = x.Candidate.BranchId, DepartmentId = x.Candidate.DepartmentId,
            Status = x.Candidate.ConversionStatus == ConversionStatus.None &&
                     x.Missing &&
                     (x.Candidate.Status == CandidateStatus.DocumentsVerified ||
                      x.Candidate.Status == CandidateStatus.JoiningLetterSent) ? CandidateStatus.UnderReview :
                     x.Candidate.ConversionStatus == ConversionStatus.None &&
                     !x.Missing &&
                     x.Candidate.DetailsSubmittedAt.HasValue &&
                     (x.Candidate.Status == CandidateStatus.DetailsSubmitted ||
                      x.Candidate.Status == CandidateStatus.UnderReview) ? CandidateStatus.DocumentsVerified :
                     x.Candidate.Status,
            ConversionStatus = x.Candidate.ConversionStatus, ProposedJoiningDate = x.Candidate.ProposedJoiningDate,
            DeletedAt = x.Candidate.DeletedAt, ConcurrencyToken = x.Candidate.xmin.ToString()
        });

    public void Touch(CandidateOnboarding c)
    {
        c.UpdatedAt = clock.GetUtcNow().UtcDateTime;
        db.Entry(c).Property(x => x.UpdatedAt).IsModified = true;
    }

    public static T Clone<T>(T value)
        => JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value))!;
}