namespace Seyal.Features.Attendance.Productivity;

public sealed class ProductivityGroup : SubGroup<AttendanceGroup>
{
    public ProductivityGroup()
    {
        Configure("productivity", ep => { ep.Description(x => x.WithTags("Productivity Tracking")); });
    }
}