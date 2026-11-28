using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Contacts;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Identity.Profile;

public class UpsertMeContactRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = false)]
    public string? IfMatch { get; set; }

    public string Phone { get; set; } = string.Empty;
    public string? AlternatePhone { get; set; }
    public string Email { get; set; } = string.Empty;
}

public class UpsertMeContactValidator : Validator<UpsertMeContactRequest>
{
    public UpsertMeContactValidator()
    {
        RuleFor(x => x.Phone).NotEmpty().MaximumLength(50);
        RuleFor(x => x.AlternatePhone).MaximumLength(50);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
    }
}

public class UpdateMeContactEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<UpsertMeContactRequest, ContactDto, UpdateMeContactMapper>
{
    public override void Configure()
    {
        Put("me/contact");
        Group<IdentityGroup>();
    }

    public override async Task HandleAsync(UpsertMeContactRequest req, CancellationToken ct)
    {
        if (currentUser.UserId == null)
        {
            await Send.UnauthorizedAsync(ct);

            return;
        }

        if (currentUser.OrganizationId == null)
            throw new ApiException(400, "You must belong to a organization to set up a contact profile.");

        var contact = await dbContext.Contacts
                                     .FirstOrDefaultAsync(
                                         c => c.UserId == currentUser.UserId &&
                                              c.OrganizationId == currentUser.OrganizationId,
                                         ct);

        var isNew = false;
        var requiresMigration = false;

        if (contact == null && currentUser.EmployeeId != null)
        {
            contact = await dbContext.Contacts
                                     .FirstOrDefaultAsync(
                                         c => c.EmployeeId == currentUser.EmployeeId &&
                                              c.OrganizationId == currentUser.OrganizationId,
                                         ct);

            if (contact != null)
            {
                if (contact.UserId != null && contact.UserId != currentUser.UserId)
                    throw new ApiException(409, "This contact profile is already linked to a different user account.");

                requiresMigration = true;
            }
        }

        if (contact != null)
        {
            dbContext.RequireVersion<Contact>(contact, req.IfMatch);

            if (requiresMigration)
                contact.UserId = currentUser.UserId.Value;

            if (currentUser.EmployeeId != null && contact.EmployeeId == null)
                contact.EmployeeId = currentUser.EmployeeId;

            Map.UpdateEntity(req, contact);
        }
        else
        {
            contact = Map.ToEntity(
                req,
                currentUser.OrganizationId.Value,
                currentUser.UserId.Value,
                currentUser.EmployeeId);
            dbContext.Contacts.Add(contact);
            isNew = true;
        }

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(contact);

        if (isNew)
            await Send.CreatedAtAsync<GetMeEndpoint>(null, response, cancellation: ct);
        else
            await Send.OkAsync(response, ct);
    }
}

public sealed class UpdateMeContactMapper : Mapper<UpsertMeContactRequest, ContactDto, Contact>
{
    public Contact ToEntity(UpsertMeContactRequest r, Guid organizationId, Guid userId, Guid? employeeId)
        => new()
        {
            OrganizationId = organizationId,
            UserId = userId,
            EmployeeId = employeeId,
            Phone = r.Phone,
            AlternatePhone = r.AlternatePhone,
            Email = r.Email
        };

    public override Contact UpdateEntity(UpsertMeContactRequest r, Contact contact)
    {
        contact.Phone = r.Phone;
        contact.AlternatePhone = r.AlternatePhone;
        contact.Email = r.Email;

        return contact;
    }

    public override ContactDto FromEntity(Contact contact)
        => new()
        {
            DeletedAt = contact.DeletedAt,
            Phone = contact.Phone,
            AlternatePhone = contact.AlternatePhone,
            Email = contact.Email,
            ConcurrencyToken = contact.xmin.ToString()
        };
}