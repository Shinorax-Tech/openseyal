namespace Seyal.Features.Attendance.Regularizations;

public sealed class RegularizationGroup : Group
{
    public RegularizationGroup()
    {
        Configure("attendance/regularizations", ep => ep.Description(x => x.WithTags("Attendance Regularizations")));
    }
}