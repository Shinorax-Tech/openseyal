using Seyal.Domain.Enums;

namespace Seyal.Features.AuditLogs.Logs;

[ApiResource("AuditLogs", Operations = ApiOps.Read)]
public class AuditLogResponse
{
    public Guid Id { get; set; }
    public Guid? EmployeeId { get; set; }
    public string? EmployeeName { get; set; }
    public Guid? UserId { get; set; }
    public string? UserName { get; set; }
    public AuditActionType ActionType { get; set; }
    public string? Summary { get; set; }
    public string? EntityId { get; set; }
    public string? EntityType { get; set; }

    [ApiField(TypeOverride = "json", Filterable = false, Sortable = false)]
    public string? Changes { get; set; }

    public DateTime CreatedAt { get; set; }
}