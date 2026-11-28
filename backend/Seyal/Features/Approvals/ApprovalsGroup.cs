namespace Seyal.Features.Approvals;

public sealed class ApprovalsGroup : Group
{
    public ApprovalsGroup()
    {
        Configure("approvals", ep => ep.Description(x => x.WithTags("Approvals")));
    }
}