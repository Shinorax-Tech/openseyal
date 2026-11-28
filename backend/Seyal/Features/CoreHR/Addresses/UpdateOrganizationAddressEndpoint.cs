using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Organizations;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Addresses;

public class UpdateOrganizationAddressEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<UpsertAddressRequest, AddressDto, AddressMapper>
{
    public override void Configure()
    {
        Put("organizations/{id}/address");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.OrganizationManage);
    }

    public override async Task HandleAsync(UpsertAddressRequest req, CancellationToken ct)
    {
        currentUser.EnsureScope(AppPermissions.OrganizationManage, null);

        if (req.Id != currentUser.OrganizationId)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var organizationExists = await dbContext.Organizations.AnyAsync(c => c.Id == req.Id, ct);

        if (!organizationExists)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var address = await dbContext.Addresses.FirstOrDefaultAsync(a => a.OrganizationId == req.Id, ct);
        var isNew = false;

        if (address != null)
        {
            dbContext.RequireVersion<Address>(address, req.IfMatch);

            Map.UpdateEntity(req, address);
        }
        else
        {
            address = Map.ToOrganizationAddress(req.Id, req);
            dbContext.Addresses.Add(address);
            isNew = true;
        }

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(address);

        if (isNew)
            await Send.CreatedAtAsync<GetOrganizationEndpoint>(new { id = req.Id }, response, cancellation: ct);
        else
            await Send.OkAsync(response, ct);
    }
}