using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Branches;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Addresses;

public class UpdateBranchAddressEndpoint(AppDbContext dbContext,
                                         ICurrentUserService currentUser)
    : Endpoint<UpsertAddressRequest, AddressDto, AddressMapper>
{
    public override void Configure()
    {
        Put("branches/{id}/address");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.OrganizationManage);
    }

    public override async Task HandleAsync(UpsertAddressRequest req, CancellationToken ct)
    {
        var branchExists = await dbContext.Branches
                                          .AuthorizeScope(currentUser, AppPermissions.OrganizationManage)
                                          .AnyAsync(b => b.Id == req.Id, ct);

        if (!branchExists)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var address = await dbContext.Addresses.FirstOrDefaultAsync(a => a.BranchId == req.Id, ct);
        var isNew = false;

        if (address != null)
        {
            dbContext.RequireVersion<Address>(address, req.IfMatch);

            Map.UpdateEntity(req, address);
        }
        else
        {
            address = Map.ToBranchAddress(req.Id, req);
            dbContext.Addresses.Add(address);
            isNew = true;
        }

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(address);

        if (isNew)
            await Send.CreatedAtAsync<GetBranchEndpoint>(new { id = req.Id }, response, cancellation: ct);
        else
            await Send.OkAsync(response, ct);
    }
}