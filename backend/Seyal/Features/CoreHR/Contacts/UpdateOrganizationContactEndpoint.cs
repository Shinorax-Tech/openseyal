using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Organizations;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Contacts;

public class UpdateOrganizationContactEndpoint(AppDbContext dbContext,
                                               ICurrentUserService currentUser)
    : Endpoint<UpsertContactRequest, ContactDto, UpdateOrganizationContactMapper>
{
    public override void Configure()
    {
        Put("organizations/{id}/contact");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.OrganizationManage);
    }

    public override async Task HandleAsync(UpsertContactRequest req, CancellationToken ct)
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

        var contact = await dbContext.Contacts.FirstOrDefaultAsync(c => c.TargetOrganizationId == req.Id, ct);
        var isNew = false;

        if (contact != null)
        {
            dbContext.RequireVersion<Contact>(contact, req.IfMatch);

            Map.UpdateEntity(req, contact);
        }

        if (contact == null)
        {
            contact = Map.ToEntity(req);
            dbContext.Contacts.Add(contact);
            isNew = true;
        }

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(contact);

        if (isNew)
            await Send.CreatedAtAsync<GetOrganizationEndpoint>(new { id = req.Id }, response, cancellation: ct);
        else
            await Send.OkAsync(response, ct);
    }
}

public sealed class UpdateOrganizationContactMapper : Mapper<UpsertContactRequest, ContactDto, Contact>
{
    public override Contact ToEntity(UpsertContactRequest r)
        => new()
        {
            OrganizationId = r.Id,
            TargetOrganizationId = r.Id,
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