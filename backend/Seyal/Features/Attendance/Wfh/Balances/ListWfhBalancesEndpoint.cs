using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Wfh;

public class ListWfhBalancesEndpoint(AppDbContext db, ICurrentUserService currentUser)
    : Endpoint<WfhBalanceListQuery, Paging<WfhBalanceDirectoryResponse>>
{
    public override void Configure()
    {
        Get("balances");
        Group<WfhGroup>();
    }

    public override async Task HandleAsync(WfhBalanceListQuery r, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }
        var result = await WfhBalanceDirectory.Query(db, currentUser)
                                              .OrderBy(e => e.EmployeeName).ThenBy(e => e.EmployeeId)
                                              .GridifyAsync(r, ct, WfhBalanceDirectory.Mapper());
        foreach (var row in result.Data)
            WfhBalanceDirectory.Complete(row);
        await Send.OkAsync(result, ct);
    }
}

public class WfhBalanceListQuery : GridifyQuery;