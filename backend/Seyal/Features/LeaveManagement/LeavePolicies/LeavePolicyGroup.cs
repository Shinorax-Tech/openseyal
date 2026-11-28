namespace Seyal.Features.LeaveManagement.LeavePolicies;

public class LeavePolicyGroup : SubGroup<LeaveGroup>
{
    public LeavePolicyGroup()
    {
        Configure("policies", ep => { ep.Description(x => x.WithTags("Leave Policies")); });
    }
}