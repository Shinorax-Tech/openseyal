using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Jobs;
using Seyal.Features.Notifications.Services;

namespace Seyal.Features.Notifications.Handlers.CoreHR;

public class EmployeeInvitedHandler(IServiceScopeFactory scopeFactory,
                                    ILogger<EmployeeInvitedHandler> logger) : IEventHandler<EmployeeInvitedEvent>
{
    public async Task HandleAsync(EmployeeInvitedEvent ev, CancellationToken ct)
    {
        try
        {
            using var scope = scopeFactory.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var renderingService = scope.ServiceProvider.GetRequiredService<ITemplateRenderingService>();

            dbContext.CurrentOrganizationId = ev.OrganizationId;
            var organization = await dbContext.Organizations.AsNoTracking()
                                              .FirstOrDefaultAsync(c => c.Id == ev.OrganizationId, ct);
            var inviter = await dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == ev.InvitedById, ct);
            var roles = await dbContext.Roles.AsNoTracking().Where(r => ev.RoleIds.Contains(r.Id)).Select(r => r.Name)
                                       .ToListAsync(ct);

            if (organization == null || inviter == null)
                return;

            var payload = new
            {
                OrganizationName = organization.Name,
                InviterName = $"{inviter.FirstName} {inviter.LastName}",
                RoleName = string.Join(", ", roles),
                ev.Email,
                EmployeeCode = ev.EmployeeCode ?? string.Empty
            };

            // Only email is possible (no device registered yet for push)
            var emailContent = await renderingService.RenderAsync(
                                   ev.OrganizationId,
                                   null, // Global organization template
                                   NotificationEventType.EmployeeInvited,
                                   NotificationChannel.Email,
                                   payload,
                                   ct);

            await new SendEmailCommand
            {
                ToEmail = ev.Email,
                ToName = ev.Email,
                Subject = emailContent.Subject,
                Body = emailContent.Body
            }.QueueJobAsync(ct: ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to dispatch invitation email to {Email}", ev.Email);
        }
    }
}