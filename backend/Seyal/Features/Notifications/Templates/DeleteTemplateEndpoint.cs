using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Notifications.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Notifications.Templates;

public class DeleteTemplateRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeleteTemplateEndpoint(AppDbContext dbContext,
                                    ICurrentUserService currentUser,
                                    ITemplateRenderingService templateRenderingService)
    : Endpoint<DeleteTemplateRequest>
{
    public override void Configure()
    {
        Delete("templates/{id}");
        Group<NotificationGroup>();
        Definition.RequirePermission(AppPermissions.NotificationTemplatesManage);
    }

    public override async Task HandleAsync(DeleteTemplateRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var template = await dbContext.NotificationTemplates.AuthorizeScope(
                                          currentUser,
                                          AppPermissions.NotificationTemplatesManage)
                                      .FirstOrDefaultAsync(
                                          t => t.Id == req.Id && t.OrganizationId == organizationId,
                                          ct);

        if (template == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(template, req.IfMatch);

        dbContext.NotificationTemplates.Remove(template);

        await dbContext.SaveChangesAsync(ct);

        // Clear it out of the cache so it falls back appropriately
        await templateRenderingService.InvalidateTemplateCacheAsync(
            organizationId,
            template.BranchId,
            template.EventType,
            template.Channel,
            ct);

        await Send.NoContentAsync(ct);
    }
}