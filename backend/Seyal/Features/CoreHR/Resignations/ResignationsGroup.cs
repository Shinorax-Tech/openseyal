namespace Seyal.Features.CoreHR.Resignations;

public class ResignationsGroup : SubGroup<CoreHRGroup>
{
    public ResignationsGroup()
    {
        Configure("resignations", ep => ep.Description(b => b.WithTags("Resignations")));
    }
}