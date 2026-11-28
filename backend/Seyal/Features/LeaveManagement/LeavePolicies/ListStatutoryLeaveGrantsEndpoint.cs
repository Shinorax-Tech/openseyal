using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>Statutory entitlement lot and its current allocation and payment totals.</summary>
public sealed record StatutoryLeaveGrantListItem
{
    public Guid Id { get; init; }
    public Guid EmployeeId { get; init; }
    public Guid CoverageId { get; init; }
    public EarnedLeaveRegime SourceRegime { get; init; }
    public DateOnly PeriodStart { get; init; }
    public DateOnly? SharedTamilNaduPeriodStart { get; init; }
    public DateOnly AssessmentThrough { get; init; }
    public DateOnly AvailableFrom { get; init; }
    public decimal GrantedDays { get; init; }
    public decimal RemainingDays { get; init; }
    public decimal ReservedDays { get; init; }
    public decimal PayableDays { get; init; }
    public decimal PayableReservedDays { get; init; }
    public decimal WithheldAtAccumulationLimit { get; init; }
    public bool ProtectedRefusal { get; init; }
    public Guid? RefusedRequestId { get; init; }
    public string ReviewReference { get; init; } = string.Empty;
}

public sealed class ListStatutoryLeaveGrantsEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<EarnedLeaveDirectoryRequest, Paging<StatutoryLeaveGrantListItem>>
{
    public override void Configure()
    {
        Get("earned-coverage/grants");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
        Summary(s => s.Summary = "List statutory leave grants and protected entitlement lots.");
    }

    public override async Task HandleAsync(EarnedLeaveDirectoryRequest req, CancellationToken ct)
    {
        user.EnsureScope(AppPermissions.LeavesManage, null);
        var query = db.StatutoryLeaveLots.AsNoTracking()
                      .OrderByDescending(l => l.AssessmentThrough).ThenBy(l => l.Id)
                      .Select(l => new StatutoryLeaveGrantListItem
                      {
                          Id = l.Id,
                          EmployeeId = l.EmployeeId,
                          CoverageId = l.CoverageId,
                          SourceRegime = l.SourceRegime ?? l.Coverage.Regime,
                          PeriodStart = l.PeriodStart,
                          SharedTamilNaduPeriodStart = l.SharedTamilNaduPeriodStart,
                          AssessmentThrough = l.AssessmentThrough,
                          AvailableFrom = l.AvailableFrom,
                          GrantedDays = l.GrantedDays,
                          RemainingDays = l.RemainingDays,
                          ReservedDays = l.ReservedDays,
                          PayableDays = l.PayableDays,
                          PayableReservedDays = l.PayableReservedDays,
                          WithheldAtAccumulationLimit = l.WithheldAtAccumulationLimit,
                          ProtectedRefusal = l.ProtectedRefusal,
                          RefusedRequestId = l.RefusedRequestId,
                          ReviewReference = l.ReviewReference
                      });
        await Send.OkAsync(await query.GridifyAsync(req, ct), ct);
    }
}