using Seyal.Data;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Attendance.Regularizations;

public class GetMyRegularizationsEndpoint(AppDbContext db,
                                          ICurrentUserService user,
                                          IStorageService storageService)
    : Endpoint<RegularizationListQuery, Paging<RegularizationResponse>>
{
    public override void Configure()
    {
        Get("me");
        Group<RegularizationGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(RegularizationListQuery req, CancellationToken ct)
    {
        var query = db.AttendanceRegularizationRequests.Where(r => r.EmployeeId == user.EmployeeId).AsNoTracking();
        var response = await query.Select(RegularizationMapper.Projection(storageService.PublicCdnPrefix))
                                  .WithApprovalCapabilities(user).GridifyAsync(req, ct);
        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, response), ct);
    }
}