using Seyal.Domain.Entities;
using Seyal.Domain.Enums;

namespace Seyal.Features.Notifications.Events;

public abstract class WfhEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid WfhRequestId { get; set; }
    public DateOnly StartDate { get; set; }
    public DateOnly EndDate { get; set; }
    public decimal TotalDays { get; set; }
    public string? RejectedReason { get; set; }
}

public class WfhRequestedEvent : WfhEvent;

public class WfhApprovedEvent : WfhEvent;

public class WfhRejectedEvent : WfhEvent;

public class WfhCancelledEvent : WfhEvent;

public static class WfhEvents
{
    public static async Task PublishAsync(WfhRequest r)
    {
        WfhEvent ev = r.Status switch
        {
            RequestStatus.Pending => new WfhRequestedEvent(),
            RequestStatus.Approved => new WfhApprovedEvent(),
            RequestStatus.Rejected => new WfhRejectedEvent(),
            _ => new WfhCancelledEvent()
        };
        ev.OrganizationId = r.OrganizationId;
        ev.BranchId = r.BranchId;
        ev.EmployeeId = r.EmployeeId;
        ev.WfhRequestId = r.Id;
        ev.StartDate = r.StartDate;
        ev.EndDate = r.EndDate;
        ev.TotalDays = r.TotalDays;
        ev.RejectedReason = r.RejectedReason;

        switch (ev)
        {
            case WfhRequestedEvent e:
                await e.PublishAsync(Mode.WaitForNone, CancellationToken.None);

                break;
            case WfhApprovedEvent e:
                await e.PublishAsync(Mode.WaitForNone, CancellationToken.None);

                break;
            case WfhRejectedEvent e:
                await e.PublishAsync(Mode.WaitForNone, CancellationToken.None);

                break;
            case WfhCancelledEvent e:
                await e.PublishAsync(Mode.WaitForNone, CancellationToken.None);

                break;
        }
    }
}