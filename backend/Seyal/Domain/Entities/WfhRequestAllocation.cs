namespace Seyal.Domain.Entities;

public class WfhRequestAllocation : BaseEntity
{
    public Guid WfhRequestId { get; set; }
    public Guid WfhBalanceId { get; set; }
    public decimal Days { get; set; }
    public WfhRequest Request { get; set; } = null!;
    public WfhBalance Balance { get; set; } = null!;
    public Guid OrganizationId { get; set; }
}