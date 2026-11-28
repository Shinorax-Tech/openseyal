using System.Text.Json;
using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Publishes a reviewed register page for a worker subject to Central OSH rules.</summary>
public sealed record PublishOshLeaveRegisterRequest
{
    public Guid EmployeeId { get; init; }
    public int Year { get; init; }
    public Guid? BranchId { get; init; }
    public string WorkerRegisterNumber { get; init; } = string.Empty;
    public string FatherName { get; init; } = string.Empty;
    public bool Adolescent { get; init; }
    public IReadOnlyList<OshLeaveRegisterRow> Rows { get; init; } = [];
    public string ReviewReference { get; init; } = string.Empty;

    [FromHeader(HeaderName = "If-Match", IsRequired = false)]
    public string? IfMatch { get; init; }
}

public sealed class PublishOshLeaveRegisterValidator : Validator<PublishOshLeaveRegisterRequest>
{
    public PublishOshLeaveRegisterValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.Year).InclusiveBetween(1900, 9998);
        RuleFor(x => x.WorkerRegisterNumber).NotEmpty().MaximumLength(100);
        RuleFor(x => x.FatherName).NotEmpty().MaximumLength(200);
        RuleFor(x => x.ReviewReference).NotEmpty().MaximumLength(200);
        RuleFor(x => x.Rows).Cascade(CascadeMode.Stop).NotEmpty().Must(rows => rows.Count <= 500);
        RuleForEach(x => x.Rows).NotNull().ChildRules(row =>
        {
            row.RuleFor(r => r.AccumulatedCarryForwardDays).GreaterThanOrEqualTo(0m);
            row.RuleFor(r => r.AmountPaidInLieu).GreaterThanOrEqualTo(0m);
            row.RuleFor(r => r.SicknessOrAccidents).MaximumLength(500);
            row.RuleFor(r => r.AuthorisedLeave).MaximumLength(500);
            row.RuleFor(r => r.LockoutOrLegalStrike).MaximumLength(500);
            row.RuleFor(r => r.InvoluntaryUnemployment).MaximumLength(500);
            row.RuleFor(r => r.OtherInterruptions).MaximumLength(500);
            row.RuleFor(r => r.AdvanceWages).MaximumLength(500);
            row.RuleFor(r => r.Remarks).MaximumLength(500);
        });
    }
}

public sealed class PublishOshLeaveRegisterEndpoint(AppDbContext db,
                                                    ICurrentUserService user,
                                                    OshLeaveRegisterScope registerScope,
                                                    IEmployeeAssignmentService assignments)
    : Endpoint<PublishOshLeaveRegisterRequest, OshLeaveRegisterResponse>
{
    public override void Configure()
    {
        Post("earned-coverage/form-xx/{employeeId}/{year}");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
        Description(b => b.ClearDefaultProduces(200).Produces<OshLeaveRegisterResponse>(201));
    }

    public override async Task HandleAsync(PublishOshLeaveRegisterRequest req, CancellationToken ct)
    {
        var organizationId = user.OrganizationId!.Value;

        if (user.UserId is not { } reviewer)
            throw new ApiException(403, "A reviewer identity is required.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await assignments.LockAsync(organizationId, req.EmployeeId, ct);
        var owner = await registerScope.ResolveAsync(organizationId, req.EmployeeId, req.Year, req.BranchId, ct);
        user.EnsureScope(AppPermissions.LeavesManage, owner.BranchId, owner.DepartmentId);
        var yearEntries = db.OshLeaveRegisterEntries.Where(r => r.EmployeeId == req.EmployeeId && r.Year == req.Year);
        var previous = await yearEntries.Where(r => r.BranchId == owner.BranchId)
                                        .OrderByDescending(r => r.Revision).FirstOrDefaultAsync(ct);

        if (previous != null)
        {
            user.EnsureScope(AppPermissions.LeavesManage, previous.BranchId, previous.DepartmentId);
            db.RequireVersion(previous, req.IfMatch);
        }
        else if (req.IfMatch != null)
            throw new ApiException(412, "There is no prior reviewed register page for the supplied token.");

        var entry = new OshLeaveRegisterEntry
        {
            OrganizationId = organizationId, BranchId = owner.BranchId, DepartmentId = owner.DepartmentId,
            EmployeeId = req.EmployeeId, Year = req.Year, ReviewedByUserId = reviewer,
            Revision = (await yearEntries.MaxAsync(r => (int?)r.Revision, ct) ?? 0) + 1
        };
        var form = new OshLeaveRegisterResponse(
            entry.Id,
            entry.Revision,
            string.Empty,
            owner.JoinedAt,
            owner.Establishment,
            owner.Name,
            owner.Department,
            req.WorkerRegisterNumber.Trim(),
            req.FatherName.Trim(),
            req.Adolescent,
            req.Rows,
            req.ReviewReference.Trim());
        entry.RecordJson = JsonSerializer.Serialize(form);
        db.OshLeaveRegisterEntries.Add(entry);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await Send.CreatedAtAsync<GetReviewedOshLeaveRegisterEndpoint>(
            new { employeeId = req.EmployeeId, year = req.Year, branchId = owner.BranchId },
            form with { ConcurrencyToken = entry.xmin.ToString(), BranchId = owner.BranchId },
            cancellation: ct);
    }
}