namespace Seyal.Features.Identity;

public sealed class IdentityGroup : Group
{
    public IdentityGroup()
    {
        Configure("", ep => { ep.Description(x => x.WithTags("Identity & Access")); });
    }
}