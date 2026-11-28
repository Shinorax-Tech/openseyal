using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class AttendanceRegularizationRequest : ApprovalRequestBase
{
    public Guid? SessionId { get; set; }
    public AttendanceSession? Session { get; set; }
    public uint? OriginalSessionConcurrencyToken { get; set; }
    public Guid? ResultingSessionId { get; set; }

    /// <summary>Captured submission deadline. A timely submission does not expire while awaiting review.</summary>
    public DateTime? EligibilityDeadlineAt { get; set; }

    [EmployeeHistoryDate]
    public DateOnly Date { get; set; }

    public DateTime CheckIn { get; set; }
    public DateTime? CheckOut { get; set; }
    public string Timezone { get; set; } = "UTC";
    public RegularizationReasonType ReasonType { get; set; }
    public string Reason { get; set; } = "";
    public RequestStatus Status { get; set; } = RequestStatus.Pending;
}