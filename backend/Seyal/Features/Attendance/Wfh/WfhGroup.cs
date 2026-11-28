namespace Seyal.Features.Attendance.Wfh;

public sealed class WfhGroup : Group
{
    public WfhGroup()
    {
        Configure("attendance/wfh", ep => ep.Description(x => x.WithTags("Attendance WFH")));
    }
}