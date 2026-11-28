namespace Seyal.Features.Notifications.Jobs;

public class SendPushCommand : ICommand
{
    public Guid? OrganizationId { get; set; }
    public Guid EmployeeId { get; set; }
    public string Subject { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string? TargetUrl { get; set; }
}