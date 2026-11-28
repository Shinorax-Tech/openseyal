using FluentValidation;
using Seyal.Domain.Entities;

namespace Seyal.Features.CoreHR.Addresses;

public class AddressDto
{
    public DateTime? DeletedAt { get; set; }
    public string AddressLine { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string Zip { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public double? Lat { get; set; }
    public double? Long { get; set; }
    public string ConcurrencyToken { get; set; } = string.Empty;
}

public class UpsertAddressRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = false)]
    public string? IfMatch { get; set; }

    public string AddressLine { get; set; } = string.Empty;
    public string City { get; set; } = string.Empty;
    public string State { get; set; } = string.Empty;
    public string Zip { get; set; } = string.Empty;
    public string Country { get; set; } = string.Empty;
    public double? Lat { get; set; }
    public double? Long { get; set; }
}

public class UpsertAddressValidator : Validator<UpsertAddressRequest>
{
    public UpsertAddressValidator()
    {
        RuleFor(x => x.AddressLine).MaximumLength(256);
        RuleFor(x => x.City).MaximumLength(256);
        RuleFor(x => x.State).MaximumLength(256);
        RuleFor(x => x.Zip).MaximumLength(50);
        RuleFor(x => x.Country).MaximumLength(256);

        RuleFor(x => x.Lat).InclusiveBetween(-90, 90).When(x => x.Lat.HasValue);
        RuleFor(x => x.Long).InclusiveBetween(-180, 180).When(x => x.Long.HasValue);
    }
}

public class AddressMapper : Mapper<UpsertAddressRequest, AddressDto, Address>
{
    public Address ToBranchAddress(Guid branchId, UpsertAddressRequest r)
        => new()
        {
            BranchId = branchId,
            AddressLine = r.AddressLine,
            City = r.City,
            State = r.State,
            Zip = r.Zip,
            Country = r.Country,
            Lat = r.Lat,
            Long = r.Long
        };

    public Address ToOrganizationAddress(Guid organizationId, UpsertAddressRequest r)
        => new()
        {
            OrganizationId = organizationId,
            AddressLine = r.AddressLine,
            City = r.City,
            State = r.State,
            Zip = r.Zip,
            Country = r.Country,
            Lat = r.Lat,
            Long = r.Long
        };

    public Address ToEmployeeAddress(Guid employeeId, UpsertAddressRequest r)
        => new()
        {
            EmployeeId = employeeId,
            AddressLine = r.AddressLine,
            City = r.City,
            State = r.State,
            Zip = r.Zip,
            Country = r.Country,
            Lat = r.Lat,
            Long = r.Long
        };

    public override Address UpdateEntity(UpsertAddressRequest r, Address address)
    {
        address.AddressLine = r.AddressLine;
        address.City = r.City;
        address.State = r.State;
        address.Zip = r.Zip;
        address.Country = r.Country;
        address.Lat = r.Lat;
        address.Long = r.Long;

        return address;
    }

    public override AddressDto FromEntity(Address address)
        => new()
        {
            DeletedAt = address.DeletedAt,
            AddressLine = address.AddressLine,
            City = address.City,
            State = address.State,
            Zip = address.Zip,
            Country = address.Country,
            Lat = address.Lat,
            Long = address.Long,
            ConcurrencyToken = address.xmin.ToString()
        };
}