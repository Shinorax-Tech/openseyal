using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Attendance.Regularizations;

public class GetRegularizationsEndpoint(AppDbContext db,
                                        ICurrentUserService user,
                                        IStorageService storageService)
    : Endpoint<RegularizationListQuery, Paging<RegularizationResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<RegularizationGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(RegularizationListQuery req, CancellationToken ct)
    {
        var query = db.AttendanceRegularizationRequests.AuthorizeAnyScope(
            user,
            [AppPermissions.AttendanceRead, AppPermissions.AttendanceManage],
            true,
            true,
            includeApprovals: true).AsNoTracking();
        var response = await query.Select(RegularizationMapper.Projection(storageService.PublicCdnPrefix))
                                  .WithApprovalCapabilities(user)
                                  .Actionable(req.ActionableOnly).GridifyAsync(req, ct);
        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, response), ct);
    }
}