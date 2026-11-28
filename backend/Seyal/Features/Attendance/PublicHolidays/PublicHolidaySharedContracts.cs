using System.Linq.Expressions;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;

namespace Seyal.Features.Attendance.PublicHolidays;

[ApiResource("PublicHolidays")]
public class PublicHolidayResponse
{
    public static Expression<Func<PublicHoliday, PublicHolidayResponse>> Projection { get; } = h => new()
    {
        DeletedAt = h.DeletedAt,
        Id = h.Id,
        Name = h.Name,
        Date = h.Date,
        Type = h.Type,
        BranchId = h.BranchId,
        BranchName = h.Branch != null ? h.Branch.Name : null,
        ConcurrencyToken = h.xmin.ToString()
    };

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public DateOnly Date { get; set; }
    public PublicHolidayType Type { get; set; }

    // Null means organization-wide
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}