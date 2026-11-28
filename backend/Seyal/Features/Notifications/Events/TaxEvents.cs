using Seyal.Domain.Enums;

namespace Seyal.Features.Notifications.Events;

public class TaxDeclarationSubmittedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid DeclarationId { get; set; }
    public string FiscalYear { get; set; } = string.Empty;
    public TaxRegime TaxRegime { get; set; }
}

public class TaxDeclarationApprovedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid DeclarationId { get; set; }
    public string FiscalYear { get; set; } = string.Empty;
}

public class TaxDeclarationRejectedEvent : BranchNotificationEvent
{
    public Guid EmployeeId { get; set; }
    public Guid DeclarationId { get; set; }
    public string FiscalYear { get; set; } = string.Empty;
}