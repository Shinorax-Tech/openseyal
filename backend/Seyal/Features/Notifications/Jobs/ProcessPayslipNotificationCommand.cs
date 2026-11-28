namespace Seyal.Features.Notifications.Jobs;

public class ProcessPayslipNotificationCommand : ICommand
{
    public Guid OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid PayslipId { get; set; }
    public DateOnly PayPeriodStart { get; set; }
    public DateOnly PayPeriodEnd { get; set; }
}