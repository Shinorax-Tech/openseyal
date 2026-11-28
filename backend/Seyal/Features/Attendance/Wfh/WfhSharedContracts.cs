namespace Seyal.Features.Attendance.Wfh;

public class WfhIdRequest
{
    public Guid Id { get; set; }
}

public class WfhListQuery : GridifyQuery
{
    public bool ActionableOnly { get; set; }
}