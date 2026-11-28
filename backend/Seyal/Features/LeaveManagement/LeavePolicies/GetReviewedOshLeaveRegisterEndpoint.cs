using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

public sealed class GetReviewedOshLeaveRegisterEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetOshLeaveRegisterRequest, OshLeaveRegisterResponse>
{
    public override void Configure()
    {
        Get("earned-coverage/form-xx/{employeeId}/{year}/reviewed");
        Group<LeavePolicyGroup>();
        Definition.RequirePermission(AppPermissions.LeavesManage);
        Summary(s => s.Summary = "Read the latest reviewed Form XX page and its revision token.");
    }

    public override async Task HandleAsync(GetOshLeaveRegisterRequest req, CancellationToken ct)
    {
        var row = await OshLeaveRegisterReads.Latest(db, req).FirstOrDefaultAsync(ct);

        if (row == null || !user.CanAccess(AppPermissions.LeavesManage, row.BranchId, row.DepartmentId))
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(OshLeaveRegisterReads.ReadPage(row), ct);
    }
}