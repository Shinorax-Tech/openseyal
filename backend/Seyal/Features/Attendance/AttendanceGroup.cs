namespace Seyal.Features.Attendance;

public sealed class AttendanceGroup : Group
{
    public AttendanceGroup()
    {
        Configure("", ep => { ep.Description(x => x.WithTags("Attendance & Shifts")); });
    }
}