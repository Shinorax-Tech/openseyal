using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Employees;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Contacts;

public class UpdateEmployeeContactEndpoint(AppDbContext dbContext,
                                           ICurrentUserService currentUser)
    : Endpoint<UpsertContactRequest, ContactDto, UpdateEmployeeContactMapper>
{
    public override void Configure()
    {
        Put("employees/{id}/contact");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(UpsertContactRequest req, CancellationToken ct)
    {
        var employee = await dbContext.Employees
                                      .AuthorizeScope(currentUser, AppPermissions.EmployeesManage)
                                      .FirstOrDefaultAsync(e => e.Id == req.Id, ct);

        if (employee == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var contact = await dbContext.Contacts
                                     .FirstOrDefaultAsync(
                                         c => c.EmployeeId == req.Id && c.OrganizationId == employee.OrganizationId,
                                         ct);

        var isNew = false;
        var requiresMigration = false;

        if (contact == null)
        {
            contact = await dbContext.Contacts
                                     .FirstOrDefaultAsync(
                                         c => c.UserId == employee.UserId &&
                                              c.OrganizationId == employee.OrganizationId,
                                         ct);

            if (contact != null)
            {
                if (contact.EmployeeId != null && contact.EmployeeId != req.Id)
                {
                    throw new ApiException(
                        409,
                        "This contact profile is already linked to a different employee record.");
                }

                requiresMigration = true;
            }
        }

        if (contact != null)
        {
            dbContext.RequireVersion<Contact>(contact, req.IfMatch);

            if (requiresMigration)
                contact.EmployeeId = employee.Id;

            Map.UpdateEntity(req, contact);
        }
        else
        {
            contact = Map.ToEntity(req, employee);
            dbContext.Contacts.Add(contact);
            isNew = true;
        }

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(contact);

        if (isNew)
            await Send.CreatedAtAsync<GetEmployeeEndpoint>(new { id = req.Id }, response, cancellation: ct);
        else
            await Send.OkAsync(response, ct);
    }
}

public sealed class UpdateEmployeeContactMapper : Mapper<UpsertContactRequest, ContactDto, Contact>
{
    public Contact ToEntity(UpsertContactRequest r, Employee employee)
        => new()
        {
            OrganizationId = employee.OrganizationId,
            EmployeeId = employee.Id,
            UserId = employee.UserId,
            Phone = r.Phone,
            AlternatePhone = r.AlternatePhone,
            Email = r.Email
        };

    public override Contact UpdateEntity(UpsertContactRequest r, Contact e)
    {
        e.Phone = r.Phone;
        e.AlternatePhone = r.AlternatePhone;
        e.Email = r.Email;

        return e;
    }

    public override ContactDto FromEntity(Contact e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Phone = e.Phone,
            AlternatePhone = e.AlternatePhone,
            Email = e.Email,
            ConcurrencyToken = e.xmin.ToString()
        };
}