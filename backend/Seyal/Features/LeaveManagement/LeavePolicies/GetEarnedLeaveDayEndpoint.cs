using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

/// <summary>The recorded version of a reviewed day fact.</summary>
public sealed record EarnedLeaveDayResponse(Guid EmployeeId,
                                            Guid BranchId,
                                            DateOnly Date,
                                            int Revision,
                                            OshEarnedLeaveDayKind Kind,
                                            string Evidence,
                                            string ConcurrencyToken)
{
    internal static EarnedLeaveDayResponse From(EarnedLeaveDayFact fact)
        => new(
            fact.EmployeeId,
            fact.BranchId,
            fact.Date,
            fact.Revision,
            fact.Kind,
            fact.Evidence,
            fact.xmin.ToString());
}

/// <summary>Reads the current reviewed revision for an employee and work date.</summary>
public sealed record GetEarnedLeaveDayRequest
{
    public Guid EmployeeId { get; init; }
    public DateOnly Date { get; init; }
}

public sealed class GetEarnedLeaveDayEndpoint(AppDbContext db, ICurrentUserService currentUser)
    : Endpoint<GetEarnedLeaveDayRequest, EarnedLeaveDayResponse>
{
    public override void Configure()
    {
        Get("earned-coverage/day-facts/{employeeId}/{date}");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
    }

    public override async Task HandleAsync(GetEarnedLeaveDayRequest req, CancellationToken ct)
    {
        var latest = await db.EarnedLeaveDayFacts.AsNoTracking()
                             .Where(f => f.EmployeeId == req.EmployeeId && f.Date == req.Date)
                             .OrderByDescending(f => f.Revision)
                             .FirstOrDefaultAsync(ct);

        if (latest == null || !currentUser.CanAccess(AppPermissions.LeavesManage, latest.BranchId, latest.DepartmentId))
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(EarnedLeaveDayResponse.From(latest), ct);
    }
}