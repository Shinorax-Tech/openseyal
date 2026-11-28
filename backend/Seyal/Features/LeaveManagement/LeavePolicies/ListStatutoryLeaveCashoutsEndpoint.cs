using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>A statutory payout available for review in its assessment branch and department.</summary>
public sealed record StatutoryLeaveCashoutListItem
{
    public Guid Id { get; init; }
    public Guid EmployeeId { get; init; }
    public Guid BranchId { get; init; }
    public Guid? DepartmentId { get; init; }
    public DateOnly AsOf { get; init; }
    public EarnedLeaveRegime SourceRegime { get; init; }
    public StatutoryLeaveCashoutKind Kind { get; init; }
    public StatutoryLeaveCashoutState State { get; init; }
    public decimal Days { get; init; }
    public decimal PayoutAmount { get; init; }
    public decimal TaxableAmount { get; init; }
    public Guid? PaySlipId { get; init; }
}

public sealed class ListStatutoryLeaveCashoutsEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<EarnedLeaveDirectoryRequest, Paging<StatutoryLeaveCashoutListItem>>
{
    public override void Configure()
    {
        Get("earned-coverage/cashouts");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
        Summary(s => s.Summary = "List statutory cashouts available to both leave management and payroll.");
    }

    public override async Task HandleAsync(EarnedLeaveDirectoryRequest req, CancellationToken ct)
    {
        var query = db.StatutoryLeaveCashouts.AsNoTracking().AuthorizeScope(user, AppPermissions.LeavesManage)
                      .ApplyBranchScope(
                          user,
                          AppPermissions.PayrollRun,
                          q => q.BranchId,
                          department: q => q.DepartmentId)
                      .OrderByDescending(q => q.AsOf).ThenBy(q => q.Id)
                      .Select(q => new StatutoryLeaveCashoutListItem
                      {
                          Id = q.Id,
                          EmployeeId = q.EmployeeId,
                          BranchId = q.BranchId,
                          DepartmentId = q.DepartmentId,
                          AsOf = q.AsOf,
                          SourceRegime = q.SourceRegime ?? q.Coverage.Regime,
                          Kind = q.Kind,
                          State = q.State,
                          Days = q.Days,
                          PayoutAmount = q.PayoutAmount,
                          TaxableAmount = q.TaxableAmount,
                          PaySlipId = q.PaySlipId
                      });
        await Send.OkAsync(await query.GridifyAsync(req, ct), ct);
    }
}