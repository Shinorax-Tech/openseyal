namespace Seyal.Features.Notifications.Jobs;

public class SendEmailCommand : ICommand
{
    public string ToEmail { get; set; } = string.Empty;
    public string? ToName { get; set; }
    public string Subject { get; set; } = string.Empty;

    /// <summary>
    /// The rendered HTML body of the email.
    /// </summary>
    public string Body { get; set; } = string.Empty;
}