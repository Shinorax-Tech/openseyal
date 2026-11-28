using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Notifications;
using Seyal.Features.Notifications.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Notifications.Templates;

public class UpdateTemplateEndpoint(AppDbContext dbContext,
                                    ICurrentUserService currentUser,
                                    ITemplateRenderingService templateRenderingService)
    : Endpoint<UpdateTemplateRequest, NotificationTemplateResponse, UpdateTemplateMapper>
{
    public override void Configure()
    {
        Patch("templates/{id}");
        Group<NotificationGroup>();
        Definition.RequirePermission(AppPermissions.NotificationTemplatesManage);
    }

    public override async Task HandleAsync(UpdateTemplateRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var template = await dbContext.NotificationTemplates.AuthorizeScope(
                                          currentUser,
                                          AppPermissions.NotificationTemplatesManage)
                                      .Include(t => t.Branch)
                                      .FirstOrDefaultAsync(
                                          t => t.Id == req.Id && t.OrganizationId == organizationId,
                                          ct);

        if (template == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(template, req.IfMatch);

        Map.UpdateEntity(req, template);

        await dbContext.SaveChangesAsync(ct);

        // Invalidate Cache
        await templateRenderingService.InvalidateTemplateCacheAsync(
            organizationId,
            template.BranchId,
            template.EventType,
            template.Channel,
            ct);

        await Send.OkAsync(Map.FromEntity(template), ct);
    }
}

public sealed class
    UpdateTemplateMapper : Mapper<UpdateTemplateRequest, NotificationTemplateResponse, NotificationTemplate>
{
    public override NotificationTemplateResponse FromEntity(NotificationTemplate e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            BranchId = e.BranchId,
            BranchName = e.Branch?.Name,
            EventType = e.EventType,
            Channel = e.Channel,
            SubjectTemplate = e.SubjectTemplate,
            BodyTemplate = e.BodyTemplate,
            ConcurrencyToken = e.xmin.ToString()
        };

    public override NotificationTemplate UpdateEntity(UpdateTemplateRequest r, NotificationTemplate t)
    {
        t.SubjectTemplate = r.SubjectTemplate;
        t.BodyTemplate = r.BodyTemplate;

        return t;
    }
}