using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Employees;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Addresses;

public class UpdateEmployeeAddressEndpoint(AppDbContext dbContext,
                                           ICurrentUserService currentUser)
    : Endpoint<UpsertAddressRequest, AddressDto, AddressMapper>
{
    public override void Configure()
    {
        Put("employees/{id}/address");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(UpsertAddressRequest req, CancellationToken ct)
    {
        var employeeExists = await dbContext.Employees
                                            .AuthorizeScope(currentUser, AppPermissions.EmployeesManage)
                                            .AnyAsync(e => e.Id == req.Id, ct);

        if (!employeeExists)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var address = await dbContext.Addresses.FirstOrDefaultAsync(a => a.EmployeeId == req.Id, ct);
        var isNew = false;

        if (address != null)
        {
            dbContext.RequireVersion<Address>(address, req.IfMatch);

            Map.UpdateEntity(req, address);
        }
        else
        {
            address = Map.ToEmployeeAddress(req.Id, req);
            dbContext.Addresses.Add(address);
            isNew = true;
        }

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(address);

        if (isNew)
            await Send.CreatedAtAsync<GetEmployeeEndpoint>(new { id = req.Id }, response, cancellation: ct);
        else
            await Send.OkAsync(response, ct);
    }
}