using System.Linq.Expressions;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Addresses;

namespace Seyal.Features.CoreHR.Branches;

[ApiResource("Branches")]
public class BranchResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string Code { get; set; } = string.Empty;

    [ApiField(Label = "Headquarters")]
    public bool IsHq { get; set; }

    public string? Timezone { get; set; }
    public CurrencyCode? Currency { get; set; }

    public string EmployeeCodePattern { get; set; } = "{BRANCH_CODE}-{SEQ:4}";

    public Guid? WorkWeekProfileId { get; set; }
    public string? WorkWeekProfileName { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public AddressDto? Address { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    public static Expression<Func<Branch, BranchResponse>> Projection()
        => b => new()
        {
            DeletedAt = b.DeletedAt,
            Id = b.Id,
            Name = b.Name,
            Code = b.Code,
            IsHq = b.IsHq,
            Timezone = b.Timezone,
            Currency = b.Currency,
            EmployeeCodePattern = b.EmployeeCodePattern,
            WorkWeekProfileId = b.WorkWeekProfileId,
            WorkWeekProfileName = b.WorkWeekProfile != null ? b.WorkWeekProfile.Name : null,
            Address = b.Address != null
                          ? new AddressDto
                          {
                              DeletedAt = b.Address.DeletedAt,
                              AddressLine = b.Address.AddressLine,
                              City = b.Address.City,
                              State = b.Address.State,
                              Zip = b.Address.Zip,
                              Country = b.Address.Country,
                              Lat = b.Address.Lat,
                              Long = b.Address.Long,
                              ConcurrencyToken = b.Address.xmin.ToString()
                          }
                          : null,
            ConcurrencyToken = b.xmin.ToString()
        };
}