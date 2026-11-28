using Seyal.Data;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Organizations;

public class GetOrganizationRequest
{
    public Guid Id { get; set; }
}

public class GetOrganizationEndpoint(AppDbContext dbContext,
                                     ICurrentUserService currentUser,
                                     IStorageService storageService)
    : Endpoint<GetOrganizationRequest, OrganizationResponse>
{
    public override void Configure()
    {
        Get("organizations/{id}");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
    }

    public override async Task HandleAsync(GetOrganizationRequest req, CancellationToken ct)
    {
        if (req.Id != currentUser.OrganizationId)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var cdnPrefix = storageService.PublicCdnPrefix;

        var organization = await dbContext.Organizations
                                          .IgnoreQueryFilters(["SoftDelete"])
                                          .AsNoTracking()
                                          .Where(c => c.Id == req.Id)
                                          .Select(OrganizationResponse.Projection(cdnPrefix))
                                          .FirstOrDefaultAsync(ct);

        if (organization == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (organization.DeletedAt != null && organization.OwnerId != currentUser.UserId)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        await Send.OkAsync(organization, ct);
    }
}