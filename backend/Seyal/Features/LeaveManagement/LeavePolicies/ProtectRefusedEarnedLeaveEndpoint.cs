using System.Text.Json;
using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Records an approved OSH determination that refused days qualify for protected carry-forward.</summary>
public sealed record ProtectRefusedEarnedLeaveRequest
{
    public Guid RequestId { get; init; }
    public decimal Days { get; init; }
    public string ReviewReference { get; init; } = string.Empty;

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; init; } = string.Empty;
}

/// <summary>The days reclassified from regular entitlement to protected carry-forward.</summary>
public sealed record ProtectRefusedEarnedLeaveResponse(Guid RequestId, decimal ProtectedDays);

public sealed class ProtectRefusedEarnedLeaveValidator : Validator<ProtectRefusedEarnedLeaveRequest>
{
    public ProtectRefusedEarnedLeaveValidator()
    {
        RuleFor(x => x.RequestId).NotEmpty();
        RuleFor(x => x.Days).GreaterThan(0m);
        RuleFor(x => x.ReviewReference).NotEmpty().MaximumLength(200);
    }
}

public sealed class ProtectRefusedEarnedLeaveEndpoint(AppDbContext db,
                                                      ICurrentUserService user,
                                                      IEmployeeAssignmentService assignments)
    : Endpoint<ProtectRefusedEarnedLeaveRequest, ProtectRefusedEarnedLeaveResponse>
{
    public override void Configure()
    {
        Post("earned-coverage/refusals");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
    }

    public override async Task HandleAsync(ProtectRefusedEarnedLeaveRequest req, CancellationToken ct)
    {
        var organizationId = user.OrganizationId!.Value;

        if (user.UserId is not { } reviewerId)
            throw new ApiException(403, "A reviewer identity is required.");

        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var request = await db.LeaveRequests.AuthorizeScope(user, AppPermissions.LeavesManage)
                              .SingleOrDefaultAsync(r => r.Id == req.RequestId, ct);

        if (request == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await assignments.LockAsync(organizationId, request.EmployeeId, ct);
        await db.Entry(request).ReloadAsync(ct);
        db.RequireVersion(request, req.IfMatch);

        if (request.Type != LeaveType.Earned || request.Status != RequestStatus.Rejected)
            throw new ApiException(409, "Only a rejected earned-leave request can qualify for this determination.");

        if (await db.StatutoryLeaveLots.AnyAsync(l => l.RefusedRequestId == request.Id, ct))
            throw new ApiException(409, "This request already has a protected refusal determination.");

        var allocations = await db.StatutoryLeaveAllocations.Include(a => a.Lot)
                                  .Where(a => a.RequestId == request.Id &&
                                              a.State ==
                                              StatutoryLeaveAllocationState.Released &&
                                              a.Lot.EmployeeId == request.EmployeeId &&
                                              !a.Lot.ProtectedRefusal &&
                                              (a.Lot.SourceRegime ??
                                               a.Lot.Coverage.Regime) ==
                                              EarnedLeaveRegime.OshCode)
                                  .OrderBy(a => a.Date).ThenBy(a => a.Id)
                                  .ToListAsync(ct);
        var previouslyProtected = await ReadProtectedDatesAsync(request.EmployeeId, ct);
        var requested = req.Days;
        var returnedToBalance = 0m;

        foreach (var source in allocations.GroupBy(a => a.Lot))
        {
            var lot = source.Key;
            var protectedDates = new List<ProtectedRefusalDate>();

            foreach (var allocation in source)
            {
                var dateRoom = Math.Max(0m, 1m - previouslyProtected.GetValueOrDefault(allocation.Date));
                var requestedForDate = Math.Min(requested, dateRoom);
                var fromPayable = Math.Min(
                    requestedForDate,
                    Math.Min(
                        allocation.PayableOnReleaseDays,
                        lot.PayableDays - lot.PayableReservedDays));
                var fromAvailable = Math.Min(
                    requestedForDate - fromPayable,
                    Math.Min(allocation.Days - allocation.PayableOnReleaseDays, lot.RemainingDays - lot.ReservedDays));
                var protectedForDate = fromPayable + fromAvailable;

                if (protectedForDate <= 0m)
                    continue;

                lot.PayableDays -= fromPayable;
                lot.RemainingDays -= fromAvailable;
                returnedToBalance += fromPayable;
                requested -= protectedForDate;
                previouslyProtected[allocation.Date] = 1m - dateRoom + protectedForDate;
                protectedDates.Add(new(allocation.Date, allocation.Id, protectedForDate));

                if (requested == 0m)
                    break;
            }

            var protectedDays = protectedDates.Sum(a => a.Days);

            if (protectedDays <= 0m)
                continue;

            db.StatutoryLeaveLots.Add(
                new()
                {
                    OrganizationId = organizationId, EmployeeId = request.EmployeeId, CoverageId = lot.CoverageId,
                    SourceRegime = lot.SourceRegime,
                    PeriodStart = lot.PeriodStart, AssessmentThrough = lot.AssessmentThrough,
                    SharedTamilNaduPeriodStart = lot.SharedTamilNaduPeriodStart,
                    AvailableFrom = lot.AvailableFrom, RemainingDays = protectedDays,
                    ProtectedRefusal = true, RefusedRequestId = request.Id,
                    ReviewReference = req.ReviewReference.Trim(),
                    ReviewedByUserId = reviewerId,
                    CalculationJson = JsonSerializer.Serialize(
                        new
                        {
                            OriginalLotId = lot.Id, ProtectedDates = protectedDates
                        })
                });

            if (requested == 0m)
                break;
        }

        if (requested > 0m)
            throw new ApiException(409, "Reviewed refused days exceed the available ordinary OSH allocations.");

        if (returnedToBalance > 0m)
        {
            var balance = await db.LeaveBalances.SingleOrDefaultAsync(
                              b => b.EmployeeId == request.EmployeeId && b.LeaveType == LeaveType.Earned,
                              ct) ??
                          throw new ApiException(409, "An active earned balance is required.");
            balance.Balance += returnedToBalance;
            db.LeaveTransactions.Add(
                new()
                {
                    OrganizationId = organizationId, EmployeeId = request.EmployeeId, LeaveType = LeaveType.Earned,
                    Type = LeaveTransactionType.Reversal, Change = returnedToBalance, ReferenceId = request.Id,
                    OrganizationEarnedChange = 0m,
                    Note = "OSH qualifying refusal restored excess days as protected leave"
                });
        }

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await Send.ResponseAsync(new(request.Id, req.Days), 201, ct);
    }

    private async Task<Dictionary<DateOnly, decimal>> ReadProtectedDatesAsync(Guid employeeId, CancellationToken ct)
    {
        var traces = await db.StatutoryLeaveLots.AsNoTracking()
                             .Where(l => l.EmployeeId == employeeId &&
                                         l.ProtectedRefusal &&
                                         l.RefusedRequestId != null)
                             .Select(l => l.CalculationJson).ToListAsync(ct);
        var protectedDates = new Dictionary<DateOnly, decimal>();

        foreach (var trace in traces)
        {
            using var document = JsonDocument.Parse(trace);

            if (!document.RootElement.TryGetProperty("ProtectedDates", out var dates))
                continue;

            foreach (var date in dates.Deserialize<ProtectedRefusalDate[]>() ?? [])
                protectedDates[date.Date] = protectedDates.GetValueOrDefault(date.Date) + date.Days;
        }

        return protectedDates;
    }

    private sealed record ProtectedRefusalDate(DateOnly Date, Guid AllocationId, decimal Days);
}