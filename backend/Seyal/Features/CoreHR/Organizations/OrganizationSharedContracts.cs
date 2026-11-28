using System.Linq.Expressions;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Addresses;
using Seyal.Features.CoreHR.Contacts;

namespace Seyal.Features.CoreHR.Organizations;

[ApiResource("Organizations")]
public class OrganizationResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Timezone { get; set; } = "UTC";
    public string? LegalName { get; set; }
    public string? RegistrationNumber { get; set; }
    public string? EmailDomain { get; set; }
    public BusinessEntityType Type { get; set; }
    public OrganizationStatus Status { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public string? ProfileImageUrl { get; set; }

    [ApiField(Ignore = true)]
    public string? ProfileImageConcurrencyToken { get; set; }

    public string? IndustryType { get; set; }
    public string? GstNumber { get; set; }
    public string? PanNumber { get; set; }
    public string? Website { get; set; }
    public Guid OwnerId { get; set; }
    public string OwnerName { get; set; } = string.Empty;

    [ApiField(Filterable = false, Sortable = false)]
    public AddressDto? Address { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public ContactDto? Contact { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    public static Expression<Func<Organization, OrganizationResponse>> Projection(string cdnPrefix)
        => c => new()
        {
            DeletedAt = c.DeletedAt,
            Id = c.Id,
            Name = c.Name,
            Timezone = c.Timezone,
            LegalName = c.LegalName,
            RegistrationNumber = c.RegistrationNumber,
            EmailDomain = c.EmailDomain,
            Type = c.Type,
            Status = c.Status,
            ProfileImageUrl =
                c.ProfileImage != null ? cdnPrefix + c.ProfileImage.ObjectKey : null,
            ProfileImageConcurrencyToken =
                c.ProfileImage != null ? c.ProfileImage.xmin.ToString() : null,
            IndustryType = c.IndustryType,
            GstNumber = c.GstNumber,
            PanNumber = c.PanNumber,
            Website = c.Website,
            OwnerId = c.OwnerId,
            OwnerName = c.Owner.FirstName + " " + c.Owner.LastName,
            Address = c.Address != null
                          ? new AddressDto
                          {
                              DeletedAt = c.Address.DeletedAt,
                              AddressLine = c.Address.AddressLine,
                              City = c.Address.City,
                              State = c.Address.State,
                              Zip = c.Address.Zip,
                              Country = c.Address.Country,
                              Lat = c.Address.Lat,
                              Long = c.Address.Long,
                              ConcurrencyToken = c.Address.xmin.ToString()
                          }
                          : null,
            Contact = c.Contact != null
                          ? new ContactDto
                          {
                              DeletedAt = c.Contact.DeletedAt,
                              Phone = c.Contact.Phone,
                              AlternatePhone = c.Contact.AlternatePhone,
                              Email = c.Contact.Email,
                              ConcurrencyToken = c.Contact.xmin.ToString()
                          }
                          : null,
            ConcurrencyToken = c.xmin.ToString()
        };
}