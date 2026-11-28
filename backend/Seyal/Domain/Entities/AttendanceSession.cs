using System.ComponentModel.DataAnnotations.Schema;
using NetTopologySuite.Geometries;

namespace Seyal.Domain.Entities;

public class AttendanceSession : BaseEntity, ICanSoftDelete, IHistoricalOrgStamped,
                                 IEmployeeDatedRecord
{
    public string Timezone { get; set; } = "UTC";

    public DateTime CheckIn { get; set; }
    public DateTime? CheckOut { get; set; }

    [EmployeeHistoryDate]
    public DateOnly Date { get; set; }

    public int? TotalMinutes { get; set; }

    public Point? CheckInLocation { get; set; }
    public Point? CheckOutLocation { get; set; }

    [Column(TypeName = "jsonb")]
    public List<RoutePingRecord> RoutePings { get; set; } = [];

    public Organization Organization { get; set; } = null!;
    public Employee Employee { get; set; } = null!;

    public DateTime? DeletedAt { get; set; }
    public string? DepartmentName { get; set; }
    public Guid EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public Guid OrganizationId { get; set; }
}