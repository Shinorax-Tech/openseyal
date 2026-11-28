namespace Seyal.Domain.Entities;

public class WorkWeekProfile : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public Branch? Branch { get; set; }

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    // Stores which occurrences of a weekday in a month are working days.
    // e.g. [1, 2, 3, 4, 5] = Every instance of this day is a working day
    // e.g. [1, 3, 5] = Only the 1st, 3rd, and 5th instance of this day are working days
    // e.g. [] = This day is completely off
    public int[] Monday { get; set; } = [1, 2, 3, 4, 5];
    public int[] Tuesday { get; set; } = [1, 2, 3, 4, 5];
    public int[] Wednesday { get; set; } = [1, 2, 3, 4, 5];
    public int[] Thursday { get; set; } = [1, 2, 3, 4, 5];
    public int[] Friday { get; set; } = [1, 2, 3, 4, 5];
    public int[] Saturday { get; set; } = [];
    public int[] Sunday { get; set; } = [];

    public Organization Organization { get; set; } = null!;

    // Navigation arrays for relations
    public ICollection<Branch> Branches { get; set; } = [];
    public ICollection<EmployeeAssignment> Assignments { get; set; } = [];

    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? BranchId { get; set; }

    public int[] GetWorkingOccurrences(DayOfWeek dayOfWeek)
        => dayOfWeek switch
        {
            DayOfWeek.Monday => Monday,
            DayOfWeek.Tuesday => Tuesday,
            DayOfWeek.Wednesday => Wednesday,
            DayOfWeek.Thursday => Thursday,
            DayOfWeek.Friday => Friday,
            DayOfWeek.Saturday => Saturday,
            DayOfWeek.Sunday => Sunday,
            _ => []
        };
}