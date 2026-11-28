using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Records a reviewed downward correction to unused ordinary statutory days.</summary>
public sealed record CorrectStatutoryLeaveLotRequest
{
    public Guid Id { get; init; }
    public decimal Days { get; init; }
    public string Reason { get; init; } = string.Empty;

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; init; } = string.Empty;
}

public sealed class CorrectStatutoryLeaveLotValidator : Validator<CorrectStatutoryLeaveLotRequest>
{
    public CorrectStatutoryLeaveLotValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.Days).GreaterThan(0m);
        RuleFor(x => x.Reason).NotEmpty().MaximumLength(500);
    }
}

public sealed class CorrectStatutoryLeaveLotEndpoint(AppDbContext db,
                                                     ICurrentUserService user,
                                                     IEmployeeAssignmentService assignments)
    : Endpoint<CorrectStatutoryLeaveLotRequest, StatutoryLeaveLotResponse>
{
    public override void Configure()
    {
        Post("earned-coverage/grants/{id}/correct");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
    }

    public override async Task HandleAsync(CorrectStatutoryLeaveLotRequest req, CancellationToken ct)
    {
        user.EnsureScope(AppPermissions.LeavesManage, null);

        if (user.UserId is not { } reviewer)
            throw new ApiException(403, "A reviewer identity is required.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var lot = await db.StatutoryLeaveLots.SingleOrDefaultAsync(l => l.Id == req.Id, ct);

        if (lot == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await assignments.LockAsync(lot.OrganizationId, lot.EmployeeId, ct);
        await db.Entry(lot).ReloadAsync(ct);
        db.RequireVersion<StatutoryLeaveLot>(lot, req.IfMatch);

        if (lot.ProtectedRefusal ||
            lot.SharedTamilNaduPeriodStart != null ||
            req.Days > lot.RemainingDays - lot.ReservedDays)
            throw new ApiException(409, "Corrections may only remove unused, unreserved ordinary statutory days.");

        await db.Entry(lot).Collection(l => l.Corrections).LoadAsync(ct);
        var balance = await db.LeaveBalances.SingleOrDefaultAsync(
                          b => b.EmployeeId == lot.EmployeeId && b.LeaveType == LeaveType.Earned,
                          ct) ??
                      throw new ApiException(409, "An active earned-leave balance is required.");

        lot.RemainingDays -= req.Days;
        balance.Balance -= req.Days;
        var correction = new StatutoryLeaveCorrection
        {
            OrganizationId = lot.OrganizationId, Lot = lot, ReviewedByUserId = reviewer, Reason = req.Reason.Trim(),
            Days = req.Days
        };
        db.StatutoryLeaveCorrections.Add(correction);
        db.LeaveTransactions.Add(
            new()
            {
                OrganizationId = lot.OrganizationId, EmployeeId = lot.EmployeeId, LeaveType = LeaveType.Earned,
                Type = LeaveTransactionType.Debit, Change = -req.Days, AttributionDate = lot.AssessmentThrough,
                OrganizationEarnedChange = 0m,
                Note = $"Reviewed statutory correction ({correction.Id})"
            });
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await Send.OkAsync(StatutoryLeaveLotResponse.From(lot), ct);
    }
}