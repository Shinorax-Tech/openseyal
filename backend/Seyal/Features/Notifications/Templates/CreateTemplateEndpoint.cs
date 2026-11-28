using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Notifications;
using Seyal.Features.Notifications.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Notifications.Templates;

public class CreateTemplateEndpoint(AppDbContext dbContext,
                                    ITemplateRenderingService templateRenderingService,
                                    ICurrentUserService currentUser)
    : Endpoint<CreateTemplateRequest, NotificationTemplateResponse>
{
    public override void Configure()
    {
        Description(b => b.ClearDefaultProduces(200).Produces<NotificationTemplateResponse>(201));
        Post("templates");
        Group<NotificationGroup>();
        Definition.RequirePermission(AppPermissions.NotificationTemplatesManage);
        ClaimsAll("seyal_user_id", "organization_id");
    }

    public override async Task HandleAsync(CreateTemplateRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.NotificationTemplatesManage, req.BranchId);
        var organizationId = currentUser.OrganizationId!.Value;

        if (req.BranchId.HasValue)
        {
            var branchExists =
                await dbContext.Branches.AnyAsync(
                    b => b.Id == req.BranchId.Value && b.OrganizationId == organizationId,
                    ct);

            if (!branchExists)
            {
                AddError(r => r.BranchId, "Invalid branch selected.");
                ThrowIfAnyErrors(400);
            }
        }

        var duplicateExists = await dbContext.NotificationTemplates.AuthorizeScope(
                                                 currentUser,
                                                 AppPermissions.NotificationTemplatesManage)
                                             .AnyAsync(
                                                 t => t.OrganizationId == organizationId &&
                                                      t.BranchId == req.BranchId &&
                                                      t.EventType == req.EventType &&
                                                      t.Channel == req.Channel,
                                                 ct);

        if (duplicateExists)
        {
            throw new ApiException(
                409,
                "A template for this Event Type and Channel already exists for the specified scope (Branch or Organization-wide).");
        }

        var template = new NotificationTemplate
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            BranchId = req.BranchId,
            EventType = req.EventType,
            Channel = req.Channel,
            SubjectTemplate = req.SubjectTemplate,
            BodyTemplate = req.BodyTemplate
        };

        dbContext.NotificationTemplates.Add(template);
        await dbContext.SaveChangesAsync(ct);

        // Invalidate cache immediately
        await templateRenderingService.InvalidateTemplateCacheAsync(
            organizationId,
            req.BranchId,
            req.EventType,
            req.Channel,
            ct);

        var responseDto = await dbContext.NotificationTemplates.AsNoTracking()
                                         .Where(e => e.Id == template.Id)
                                         .Select(NotificationTemplateResponse.Projection)
                                         .SingleAsync(ct);

        await Send.CreatedAtAsync<GetTemplateEndpoint>(new { id = template.Id }, responseDto, cancellation: ct);
    }
}