using Resend;

namespace Seyal.Features.Notifications.Jobs;

public class SendEmailCommandHandler(IConfiguration config,
                                     IServiceScopeFactory scopeFactory,
                                     ILogger<SendEmailCommandHandler> logger) : ICommandHandler<SendEmailCommand>
{
    public async Task ExecuteAsync(SendEmailCommand command, CancellationToken ct)
    {
        var apiToken = config["Resend:ApiToken"] ?? Environment.GetEnvironmentVariable("RESEND_APITOKEN");
        var fromEmail = config["Resend:FromEmail"] ?? "no-reply@shinorax.com";
        var fromName = config["Resend:FromName"] ?? "Seyal";

        if (string.IsNullOrWhiteSpace(apiToken))
        {
            logger.LogInformation("Resend API token is missing. Skipping email to {ToEmail}.", command.ToEmail);

            return;
        }

        try
        {
            using var scope = scopeFactory.CreateScope();
            var resend = scope.ServiceProvider.GetRequiredService<IResend>();

            var message = new EmailMessage
            {
                From = string.IsNullOrEmpty(fromName) ? fromEmail : $"{fromName} <{fromEmail}>",
                Subject = command.Subject,
                HtmlBody = command.Body
            };
            message.To.Add(command.ToEmail);

            await resend.EmailSendAsync(message, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Resend failed to send email to {ToEmail}.", command.ToEmail);

            throw;
        }
    }
}