using Seyal.Data;
using Seyal.Domain.Services;
using Seyal.Features.Approvals;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Attendance.Regularizations;

public class CancelMyRegularizationEndpoint(AppDbContext db,
                                            ICurrentUserService user,
                                            ITimezoneService timezone,
                                            TimeProvider clock,
                                            IAttendanceTimesheetSyncService timesheetSync,
                                            IStorageService storageService)
    : Endpoint<RegularizationActionRequest, RegularizationResponse>
{
    public override void Configure()
    {
        Post("me/{id}/cancel");
        Group<RegularizationGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(RegularizationActionRequest req, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var request = await RegularizationWorkflow.CancelAsync(
                          db,
                          user,
                          timezone,
                          clock,
                          timesheetSync,
                          req.Id,
                          req.IfMatch,
                          ct);
        await tx.CommitAsync(ct);
        await RegularizationWorkflow.PublishAsync(request);
        var response = await db.AttendanceRegularizationRequests.Where(r => r.Id == req.Id)
                               .Select(RegularizationMapper.Projection(storageService.PublicCdnPrefix))
                               .SingleAsync(ct);
        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, response), ct);
    }
}