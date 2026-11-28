namespace Seyal.Domain.Entities.Leave;

public sealed class StatutoryLeaveCorrection : BaseEntity
{
    public Guid LotId { get; set; }
    public StatutoryLeaveLot Lot { get; set; } = null!;
    public Guid ReviewedByUserId { get; set; }
    public decimal Days { get; set; }
    public string Reason { get; set; } = string.Empty;
    public Guid OrganizationId { get; set; }
}