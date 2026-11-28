using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Notifications.Templates;

public class GetTemplateCatalogEndpoint(ICurrentUserService currentUser)
    : EndpointWithoutRequest<TemplateCatalogResponse>
{
    public override void Configure()
    {
        Get("templates/catalog");
        Group<NotificationGroup>();
        Policies(AppPermissions.NotificationTemplatesManage);
    }

    public override Task HandleAsync(CancellationToken ct)
        => Send.OkAsync(
            new(
                currentUser.GetScope(AppPermissions.NotificationTemplatesManage).IsGlobal,
                Enum.GetValues<NotificationEventType>().Select(TemplateCatalog.Get).ToArray()),
            ct);
}