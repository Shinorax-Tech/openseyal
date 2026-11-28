using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Notifications.Templates;

public class GetTemplateRequest
{
    public Guid Id { get; set; }
}

public class GetTemplateEndpoint(AppDbContext dbContext,
                                 ICurrentUserService currentUser)
    : Endpoint<GetTemplateRequest, NotificationTemplateResponse>
{
    public override void Configure()
    {
        Get("templates/{id}");
        Group<NotificationGroup>();
        Policies(AppPermissions.NotificationTemplatesManage);
    }

    public override async Task HandleAsync(GetTemplateRequest req, CancellationToken ct)
    {
        var template = await dbContext.NotificationTemplates.AuthorizeScope(
                                          currentUser,
                                          AppPermissions.NotificationTemplatesManage,
                                          false,
                                          false,
                                          true)
                                      .AsNoTracking()
                                      .Where(t => t.Id == req.Id)
                                      .Select(NotificationTemplateResponse.Projection)
                                      .FirstOrDefaultAsync(ct);

        if (template == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(template, ct);
    }
}