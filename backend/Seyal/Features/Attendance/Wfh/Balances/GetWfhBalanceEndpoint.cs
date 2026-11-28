using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Wfh;

public class GetWfhBalanceRequest
{
    public Guid EmployeeId { get; set; }
}

public class GetWfhBalanceEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetWfhBalanceRequest, WfhBalanceDirectoryResponse>
{
    public override void Configure()
    {
        Get("balances/{employeeId:guid}");
        Group<WfhGroup>();
    }

    public override async Task HandleAsync(GetWfhBalanceRequest r, CancellationToken ct)
    {
        var row =
            await WfhBalanceDirectory.Query(db, user).FirstOrDefaultAsync(e => e.EmployeeId == r.EmployeeId, ct) ??
            throw new ApiException(404, "Employee not found.");
        WfhBalanceDirectory.Complete(row);
        await Send.OkAsync(row, ct);
    }
}