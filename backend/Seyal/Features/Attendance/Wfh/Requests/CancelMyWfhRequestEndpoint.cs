using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Approvals;
using Seyal.Features.Common.Services;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Attendance.Wfh;

public class CancelMyWfhRequestEndpoint(AppDbContext db,
                                        ITimezoneService timezone,
                                        IAttendanceTimesheetSyncService timesheetSync,
                                        TimeProvider clock,
                                        ICurrentUserService user,
                                        IStorageService storageService)
    : Endpoint<WfhActionRequest, WfhRequestResponse>
{
    public override void Configure()
    {
        Post("requests/me/{id}/cancel");
        Group<WfhGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(WfhActionRequest r, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var (request, status, error) = await WfhWorkflow.TransitionAsync(
                                           db,
                                           timezone,
                                           timesheetSync,
                                           clock,
                                           user.OrganizationId!.Value,
                                           r.Id,
                                           r.IfMatch,
                                           WfhAction.Cancel,
                                           user.EmployeeId!.Value,
                                           user,
                                           r.Reason,
                                           ct);

        if (request == null)
        {
            await tx.RollbackAsync(ct);

            throw new ApiException(status, error ?? "Request failed.");
        }
        await tx.CommitAsync(ct);
        if (request.Status != RequestStatus.Pending)
            await WfhEvents.PublishAsync(request);
        var response = WfhRequestResponse.From(
            request,
            storageService.GetPublicUrl(request.Employee.ProfileImage?.ObjectKey));
        await WfhResponseNames.PopulateAsync(db, [response], ct);
        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, response), ct);
    }
}