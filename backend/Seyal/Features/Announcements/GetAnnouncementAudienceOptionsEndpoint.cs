using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class GetAnnouncementAudienceOptionsEndpoint(ICurrentUserService user)
    : EndpointWithoutRequest<AnnouncementAudienceOptionsResponse>
{
    public override void Configure()
    {
        Get("audience/options");
        Group<AnnouncementsGroup>();
        ClaimsAll("organization_id", "employee_id");
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var scope = user.GetScope(AppPermissions.AnnouncementsManage);
        await Send.OkAsync(
            new(
                scope.HasAny,
                scope.IsGlobal,
                scope.HasAny,
                "markdown",
                256,
                10000,
                AnnouncementAudienceService.MaxTargetsPerDimension,
                AnnouncementAudienceService.MaxAudienceGroups,
                scope.IsGlobal || scope.AllowsDirectReportsOnly),
            ct);
    }
}