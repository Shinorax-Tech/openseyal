using FluentValidation;
using Npgsql;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Publishes an effective-dated statutory coverage selection.</summary>
public sealed record PublishEarnedLeaveCoverageRequest
{
    public Guid? BranchId { get; init; }
    public Guid? EmployeeId { get; init; }
    public Guid? DesignationId { get; init; }
    public DateOnly EffectiveFrom { get; init; }
    public EarnedLeaveRegime Regime { get; init; }
    public OshAppropriateGovernment? AppropriateGovernment { get; init; }
    public OshWorkerCategory? OshWorkerCategory { get; init; }
    public StatutoryEarnedLeaveRounding? ApprovedOshRounding { get; init; }
    public bool AutoPost { get; init; }
    public CombinedEarnedLeaveTreatment? CombinedTreatment { get; init; }
    public DateOnly? ReviewedTamilNaduServiceStart { get; init; }
    public string? ApprovalReference { get; init; }
}

public sealed class PublishEarnedLeaveCoverageValidator : Validator<PublishEarnedLeaveCoverageRequest>
{
    public PublishEarnedLeaveCoverageValidator()
    {
        RuleFor(x => x.Regime).IsInEnum();
        RuleFor(x => x.AppropriateGovernment).IsInEnum();
        RuleFor(x => x.OshWorkerCategory).IsInEnum();
        RuleFor(x => x.ApprovedOshRounding).IsInEnum();
        RuleFor(x => x.CombinedTreatment).IsInEnum().Null().When(x => x.Regime != EarnedLeaveRegime.Combined);
        RuleFor(x => x.CombinedTreatment).IsInEnum().When(x => x.Regime == EarnedLeaveRegime.Combined);
        RuleFor(x => x.ApprovalReference).MaximumLength(200);
        RuleFor(x => x).Must(x => x.EmployeeId == null || x.DesignationId == null)
                       .WithMessage("Select an employee or a designation.");
        RuleFor(x => x).Must(x => x.OshWorkerCategory.HasValue == x.ApprovedOshRounding.HasValue)
                       .WithMessage("Publish the OSH worker category and approved rounding together.");
        RuleFor(x => x).Must(x => !x.AutoPost ||
                                  (x.Regime == EarnedLeaveRegime.OshCode && x.OshWorkerCategory.HasValue) ||
                                  (x.Regime == EarnedLeaveRegime.TamilNaduShops &&
                                   x.ReviewedTamilNaduServiceStart.HasValue))
                       .WithMessage("Automatic posting requires an approved single-regime calculation profile.");
        RuleFor(x => x).Must(x => x.ReviewedTamilNaduServiceStart == null ||
                                  (x.Regime == EarnedLeaveRegime.TamilNaduShops &&
                                   x.EmployeeId.HasValue &&
                                   x.ReviewedTamilNaduServiceStart.Value.Year >= 1900 &&
                                   x.ReviewedTamilNaduServiceStart <= x.EffectiveFrom))
                       .WithMessage("A reviewed Tamil Nadu service date applies to an individual employee.");
        When(
            x => x.Regime is EarnedLeaveRegime.OshCode or EarnedLeaveRegime.Combined,
            () =>
            {
                RuleFor(x => x.AppropriateGovernment).NotNull();
            });
        When(
            x => x.Regime is not (EarnedLeaveRegime.OshCode or EarnedLeaveRegime.Combined),
            () =>
            {
                RuleFor(x => x.AppropriateGovernment).Null();
                RuleFor(x => x.OshWorkerCategory).Null();
                RuleFor(x => x.ApprovedOshRounding).Null();
            });
        When(
            x => x.Regime is EarnedLeaveRegime.OshCode or
                             EarnedLeaveRegime.TamilNaduShops or
                             EarnedLeaveRegime.Combined,
            () => RuleFor(x => x.ApprovalReference).NotEmpty());
        When(
            x => x.Regime == EarnedLeaveRegime.InheritOrganization,
            () =>
            {
                RuleFor(x => x.BranchId).NotNull();
                RuleFor(x => x.EmployeeId).Null();
                RuleFor(x => x.DesignationId).Null();
            });
        RuleFor(x => x).Must(x => x.Regime != EarnedLeaveRegime.InheritEstablishment ||
                                  x.EmployeeId != null ||
                                  x.DesignationId != null);
    }
}

public sealed class PublishEarnedLeaveCoverageEndpoint(AppDbContext db,
                                                       ICurrentUserService currentUser,
                                                       IEmployeeAssignmentService assignments)
    : Endpoint<PublishEarnedLeaveCoverageRequest, EarnedLeaveCoverageResponse>
{
    public override void Configure()
    {
        Post("earned-coverage");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
        Description(b => b.ClearDefaultProduces(200).Produces<EarnedLeaveCoverageResponse>(201));
    }

    public override async Task HandleAsync(PublishEarnedLeaveCoverageRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.LeavesManage, req.BranchId);
        var organizationId = currentUser.OrganizationId!.Value;

        if (req.BranchId is { } branchId && !await db.Branches.AnyAsync(b => b.Id == branchId, ct))
            throw new ApiException(400, "Invalid branch selected.", nameof(req.BranchId));
        if (req.DesignationId is { } designationId &&
            !await db.Designations.AnyAsync(d => d.Id == designationId, ct))
            throw new ApiException(400, "Invalid designation selected.", nameof(req.DesignationId));

        if (req.EmployeeId is { } employeeId)
        {
            var employee = await db.Employees.Where(e => e.Id == employeeId).Select(e => new { e.JoinedAt })
                                   .SingleOrDefaultAsync(ct);

            if (employee == null)
                throw new ApiException(400, "Invalid employee selected.", nameof(req.EmployeeId));
            if (req.ReviewedTamilNaduServiceStart < employee.JoinedAt)
                throw new ApiException(400, "Reviewed service cannot start before joining.");

            if (req.BranchId != null)
            {
                var assignment = await assignments.ResolveAsync(organizationId, employeeId, req.EffectiveFrom, ct);

                if (assignment == null || assignment.BranchId != req.BranchId)
                {
                    throw new ApiException(
                        400,
                        "The employee must be assigned to the selected branch on the effective date.");
                }

                currentUser.EnsureScope(AppPermissions.LeavesManage, assignment.BranchId, assignment.DepartmentId);
            }
        }

        var today = await assignments.TodayAsync(organizationId, ct);

        if (req.EffectiveFrom <= today)
        {
            throw new ApiException(
                400,
                "Published coverage must take effect on a future organization date.",
                nameof(req.EffectiveFrom));
        }

        var coverage = new EarnedLeaveCoverage
        {
            OrganizationId = organizationId,
            BranchId = req.BranchId,
            EmployeeId = req.EmployeeId,
            DesignationId = req.DesignationId,
            EffectiveFrom = req.EffectiveFrom,
            Regime = req.Regime,
            AppropriateGovernment = req.AppropriateGovernment,
            OshWorkerCategory = req.OshWorkerCategory,
            ApprovedOshRounding = req.ApprovedOshRounding,
            AutoPost = req.AutoPost,
            CombinedTreatment = req.CombinedTreatment,
            ReviewedTamilNaduServiceStart = req.ReviewedTamilNaduServiceStart,
            ApprovalReference = req.ApprovalReference?.Trim()
        };

        db.EarnedLeaveCoverages.Add(coverage);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation
                                           })
        {
            throw new ApiException(409, "Coverage is already published for this scope and effective date.");
        }

        await Send.CreatedAtAsync<GetEarnedLeaveCoverageVersionEndpoint>(
            new { id = coverage.Id },
            EarnedLeaveCoverageResponse.From(coverage),
            cancellation: ct);
    }
}