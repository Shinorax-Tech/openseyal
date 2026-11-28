using System.Linq.Expressions;
using Seyal.Domain.Entities;

namespace Seyal.Features.Attendance.WorkWeekProfiles;

[ApiResource("WorkWeekProfiles")]
public class WorkWeekProfileResponse
{
    public static Expression<Func<WorkWeekProfile, WorkWeekProfileResponse>> Projection { get; } = w => new()
    {
        DeletedAt = w.DeletedAt,
        Id = w.Id,
        Name = w.Name,
        BranchId = w.BranchId,
        BranchName = w.Branch == null ? null : w.Branch.Name,
        Description = w.Description,
        Monday = w.Monday,
        Tuesday = w.Tuesday,
        Wednesday = w.Wednesday,
        Thursday = w.Thursday,
        Friday = w.Friday,
        Saturday = w.Saturday,
        Sunday = w.Sunday,
        ConcurrencyToken = w.xmin.ToString()
    };

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public string? Description { get; set; }

    [ApiField(Filterable = false, Sortable = false)]
    public int[] Monday { get; set; } = [];

    [ApiField(Filterable = false, Sortable = false)]
    public int[] Tuesday { get; set; } = [];

    [ApiField(Filterable = false, Sortable = false)]
    public int[] Wednesday { get; set; } = [];

    [ApiField(Filterable = false, Sortable = false)]
    public int[] Thursday { get; set; } = [];

    [ApiField(Filterable = false, Sortable = false)]
    public int[] Friday { get; set; } = [];

    [ApiField(Filterable = false, Sortable = false)]
    public int[] Saturday { get; set; } = [];

    [ApiField(Filterable = false, Sortable = false)]
    public int[] Sunday { get; set; } = [];

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}

internal static class WorkWeekProfileRules
{
    public static bool BeValidOccurrences(int[]? occurrences)
    {
        if (occurrences == null || occurrences.Length == 0)
            return true;
        if (occurrences.Length > 5)
            return false;
        if (occurrences.Any(o => o is < 1 or > 5))
            return false;
        if (occurrences.Distinct().Count() != occurrences.Length)
            return false;

        return true;
    }
}