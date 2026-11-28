namespace Seyal.Features.CoreHR;

public sealed class CoreHRGroup : Group
{
    public CoreHRGroup()
    {
        Configure("", ep => { ep.Description(x => x.WithTags("Core HR")); });
    }
}