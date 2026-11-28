using System.Globalization;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Services;

namespace Seyal.Features.Notifications.Jobs;

public class ProcessPayslipNotificationCommandHandler(IServiceScopeFactory scopeFactory,
                                                      ILogger<ProcessPayslipNotificationCommandHandler> logger)
    : ICommandHandler<ProcessPayslipNotificationCommand>
{
    public async Task ExecuteAsync(ProcessPayslipNotificationCommand command, CancellationToken ct)
    {
        using var scope = scopeFactory.CreateScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var resolverService = scope.ServiceProvider.GetRequiredService<INotificationResolverService>();
        var renderingService = scope.ServiceProvider.GetRequiredService<ITemplateRenderingService>();

        try
        {
            dbContext.CurrentOrganizationId = command.OrganizationId;
            var slip = await dbContext.PaySlips.AsNoTracking().SingleOrDefaultAsync(
                           p => p.Id == command.PayslipId && p.EmployeeId == command.EmployeeId,
                           ct);

            if (slip == null)
                return;

            var employee = await dbContext.Employees
                                          .Include(e => e.User)
                                          .AsNoTracking()
                                          .FirstOrDefaultAsync(e => e.Id == command.EmployeeId, ct);

            if (employee == null)
                return;

            // Resolve Preferences
            var preferences = await resolverService.ResolvePreferencesAsync(
                                  command.OrganizationId,
                                  command.EmployeeId,
                                  slip.BranchId,
                                  NotificationEventType.PayrollRunPaid,
                                  ct);

            // If all channels are disabled for this user, skip to save rendering costs
            if (preferences.Values.All(enabled => !enabled))
                return;

            // Build the Payload for the Template Engine
            var (category, actionUrl) = NotificationTarget.Presentation(NotificationEventType.PayrollRunPaid);
            var payload = new
            {
                EmployeeName = $"{employee.User.FirstName} {employee.User.LastName}",
                PayPeriodStart = command.PayPeriodStart.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture),
                PayPeriodEnd = command.PayPeriodEnd.ToString("MMM dd, yyyy", CultureInfo.InvariantCulture)
            };

            if (preferences.GetValueOrDefault(NotificationChannel.InApp))
            {
                var content = await renderingService.RenderAsync(
                                  command.OrganizationId,
                                  slip.BranchId,
                                  NotificationEventType.PayrollRunPaid,
                                  NotificationChannel.InApp,
                                  payload,
                                  ct);
                await scope.ServiceProvider.GetRequiredService<IInAppNotificationService>().WriteAsync(
                    [
                        new()
                        {
                            OrganizationId = command.OrganizationId, EmployeeId = employee.Id, BranchId = slip.BranchId,
                            EventType = NotificationEventType.PayrollRunPaid, Category = category,
                            Title = content.Subject, Body = content.Body, EntityType = "PaySlip",
                            EntityId = command.PayslipId, ActionUrl = actionUrl,
                            DeduplicationKey = $"payslip:{command.PayslipId}"
                        }
                    ],
                    ct);
            }

            // Dispatch Email
            if (preferences.GetValueOrDefault(NotificationChannel.Email))
            {
                var emailContent = await renderingService.RenderAsync(
                                       command.OrganizationId,
                                       slip.BranchId,
                                       NotificationEventType.PayrollRunPaid,
                                       NotificationChannel.Email,
                                       payload,
                                       ct);

                await new SendEmailCommand
                {
                    ToEmail = employee.User.Email,
                    ToName = payload.EmployeeName,
                    Subject = emailContent.Subject,
                    Body = emailContent.Body
                }.QueueJobAsync(ct: ct);
            }

            // Dispatch Push API
            if (preferences.GetValueOrDefault(NotificationChannel.PushApi))
            {
                var pushContent = await renderingService.RenderAsync(
                                      command.OrganizationId,
                                      slip.BranchId,
                                      NotificationEventType.PayrollRunPaid,
                                      NotificationChannel.PushApi,
                                      payload,
                                      ct);

                await new SendPushCommand
                {
                    OrganizationId = command.OrganizationId,
                    EmployeeId = employee.Id,
                    Subject = pushContent.Subject,
                    Body = pushContent.Body,

                    TargetUrl = actionUrl
                }.QueueJobAsync(ct: ct);
            }
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to process payslip notification for Employee {EmployeeId}", command.EmployeeId);

            // We throw so FastEndpoints Job Queue marks it as failed and retries it later
            throw;
        }
    }
}