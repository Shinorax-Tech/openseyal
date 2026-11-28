namespace Seyal.Features.Notifications.Events;

public class PayrollRunPaidEvent : IBranchNotificationEvent
{
    public Guid PayrollRunId { get; set; }
    public DateOnly PayPeriodStart { get; set; }
    public DateOnly PayPeriodEnd { get; set; }
    public DateOnly PayDate { get; set; }
    public Guid OrganizationId { get; set; }
    public Guid BranchId { get; set; }
}