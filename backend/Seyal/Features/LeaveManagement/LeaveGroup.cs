namespace Seyal.Features.LeaveManagement;

public sealed class LeaveGroup : Group
{
    public LeaveGroup()
    {
        Configure("leaves", ep => { ep.Description(x => x.WithTags("Leave Management")); });
    }
}