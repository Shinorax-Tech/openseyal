using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Attendance.Regularizations;

public class GetRegularizationEndpoint(AppDbContext db,
                                       ICurrentUserService user,
                                       IStorageService storageService)
    : Endpoint<RegularizationIdRequest, RegularizationResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<RegularizationGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(RegularizationIdRequest req, CancellationToken ct)
    {
        var query = db.AttendanceRegularizationRequests.AuthorizeAnyScope(
            user,
            [AppPermissions.AttendanceRead, AppPermissions.AttendanceManage],
            true,
            true,
            includeApprovals: true).AsNoTracking();
        var response = await query.Where(r => r.Id == req.Id)
                                  .Select(RegularizationMapper.Projection(storageService.PublicCdnPrefix))
                                  .SingleOrDefaultAsync(ct);

        if (response == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, response), ct);
    }
}