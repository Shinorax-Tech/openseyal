using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Notifications.Templates;

public class GetTemplatesRequest : GridifyQuery
{
    [QueryParam]
    public bool IncludeDeleted { get; set; }
}

public class GetTemplatesEndpoint(AppDbContext dbContext,
                                  ICurrentUserService currentUser)
    : Endpoint<GetTemplatesRequest, Paging<NotificationTemplateResponse>>
{
    public override void Configure()
    {
        Get("templates");
        Group<NotificationGroup>();
        Policies(AppPermissions.NotificationTemplatesManage);
    }

    public override async Task HandleAsync(GetTemplatesRequest req, CancellationToken ct)
    {
        var query = dbContext.NotificationTemplates.AuthorizeScope(
            currentUser,
            AppPermissions.NotificationTemplatesManage,
            false,
            false,
            true).AsNoTracking();

        if (req.IncludeDeleted)
            query = query.IgnoreQueryFilters(["SoftDelete"]);

        var result = await query
                           .Select(NotificationTemplateResponse.Projection)
                           .GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}