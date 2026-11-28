namespace Seyal.Features.CoreHR.Invitations;

public class OnboardingOptionsRequest : GridifyQuery
{
    public OnboardingOptionsRequest()
    {
        Page = 1;
        PageSize = 20;
    }

    [QueryParam]
    public Guid BranchId { get; set; }

    [QueryParam]
    public Guid? DepartmentId { get; set; }
}

public sealed class OnboardingOption
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
}

public class OnboardingScheduleOptionsRequest : GridifyQuery
{
    public OnboardingScheduleOptionsRequest()
    {
        Page = 1;
        PageSize = 20;
    }

    [QueryParam]
    public Guid? BranchId { get; set; }

    [QueryParam]
    public Guid? DepartmentId { get; set; }
}

internal sealed class OnboardingScheduleOption
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
}

public sealed record OnboardingRoleOption(Guid Id,
                                          string Name,
                                          bool CanAssignGlobal,
                                          bool CanAssignBranch,
                                          bool CanAssignDepartment,
                                          bool CanAssignDirectReports);

public sealed record EmployeeCodePreview(string Pattern, string Example, bool IsReserved = false);