using System.ComponentModel.DataAnnotations.Schema;
using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Entities.Notifications;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class Employee : BaseEntity, ICanSoftDelete, IOrgScoped
{
    private (DateTimeOffset Instant, string Timezone, DateOnly Date)? _assignmentDate;

    public ICollection<ResignationRequest> ResignationRequests { get; set; } = [];
    public Guid UserId { get; set; }
    public string? EmployeeCode { get; set; }

    [NotMapped]
    public Guid? DesignationId => CurrentAssignment?.DesignationId;

    public ICollection<EmployeeSupervisor> Supervisors { get; set; } = [];
    public ICollection<EmployeeSupervisor> SupervisedEmployees { get; set; } = [];

    [NotMapped]
    public Guid? ShiftId => CurrentAssignment?.ShiftId;

    [NotMapped]
    public Guid? WorkWeekProfileId => CurrentAssignment?.WorkWeekProfileId;

    public EmployeeStatus Status { get; set; } = EmployeeStatus.Active;

    public DateOnly JoinedAt { get; set; }
    public DateOnly? ExitDate { get; set; }

    public int NumberOfChildren { get; set; } = 0;
    public bool IsSpeciallyAbled { get; set; } = false;
    public DateOnly? DateOfBirth { get; set; }
    public string? Gender { get; set; } // e.g., "Male", "Female", "Other"

    public string? MaritalStatus { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }

    public NotificationPreferences NotificationPreferences { get; set; } = new();

    // Navigations
    public User User { get; set; } = null!;
    public Organization Organization { get; set; } = null!;

    [NotMapped]
    public Department? Department => CurrentAssignment?.Department;

    [NotMapped]
    public Designation? Designation => CurrentAssignment?.Designation;

    [NotMapped]
    public Branch? Branch => CurrentAssignment?.Branch;

    [NotMapped]
    public Shift? Shift => CurrentAssignment?.Shift;

    [NotMapped]
    public WorkWeekProfile? WorkWeekProfile => CurrentAssignment?.WorkWeekProfile;

    public Address? Address { get; set; }
    public ProfileImage? ProfileImage { get; set; }
    public Contact? Contact { get; set; }

    [NotMapped]
    public DateTimeOffset AssignmentInstant { get; set; } = DateTimeOffset.UtcNow;

    [NotMapped]
    public DateOnly? AssignmentDateOverride { get; set; }

    [NotMapped]
    public EmployeeAssignment? CurrentAssignment
    {
        get
        {
            if (Assignments.Count == 0)
                return null;

            var date = AssignmentDateOverride ?? GetAssignmentDate();

            var active = Assignments.SingleOrDefault(a => a.CancelledAt == null &&
                                                          a.EffectiveFrom <= date &&
                                                          (a.EffectiveTo == null || date < a.EffectiveTo));

            // Display the initial organization for scheduled hires. Explicit work-date
            // resolution stays strict, and gaps after joining never fall back to history.
            return active ??
                   (AssignmentDateOverride == null && date < JoinedAt
                        ? Assignments.SingleOrDefault(a => a.CancelledAt == null && a.EffectiveFrom == JoinedAt)
                        : null);
        }
    }

    public ICollection<EmployeeAssignment> Assignments { get; set; } = [];

    // Collections
    public ICollection<BankDetail> BankDetails { get; set; } = [];
    public ICollection<LeaveRequest> LeaveRequests { get; set; } = [];
    public ICollection<LeaveRequest> ApprovedLeaveRequests { get; set; } = [];
    public ICollection<File> Files { get; set; } = [];
    public ICollection<File> VerifiedFiles { get; set; } = [];
    public ICollection<TimeSheet> TimeSheets { get; set; } = [];
    public ICollection<AttendanceSession> AttendanceSessions { get; set; } = [];
    public ICollection<PaySlip> PaySlips { get; set; } = [];
    public ICollection<Salary> Salaries { get; set; } = [];
    public ICollection<LeaveBalance> LeaveBalances { get; set; } = [];
    public ICollection<LeaveTransaction> LeaveTransactions { get; set; } = [];
    public ICollection<AuditLog> AuditLogs { get; set; } = [];
    public ICollection<EmployeeSeparation> EmployeeSeparations { get; set; } = [];
    public ICollection<PayDeduction> PayDeductions { get; set; } = [];

    // Payroll Navigations
    public ICollection<InvestmentDeclaration> InvestmentDeclarations { get; set; } = [];
    public ICollection<InvestmentDeclaration> ReviewedInvestmentDeclarations { get; set; } = [];
    public ICollection<SalaryRevision> SalaryRevisions { get; set; } = [];
    public ICollection<EmployeeFbpDeclaration> FbpDeclarations { get; set; } = [];
    public ICollection<ReimbursementClaim> ReimbursementClaims { get; set; } = [];

    public ICollection<PushSubscription> PushSubscriptions { get; set; } = [];

    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }

    [NotMapped]
    public Guid? DepartmentId => CurrentAssignment?.DepartmentId;

    [NotMapped]
    public Guid? BranchId => CurrentAssignment?.BranchId;

    Guid? IOrgScoped.EmployeeId => Id;

    private DateOnly GetAssignmentDate()
    {
        var timezone = Organization?.Timezone ??
                       throw new InvalidOperationException(
                           "Load the employee's Organization or set AssignmentDateOverride before resolving assignments.");

        if (_assignmentDate is { } cached && cached.Instant == AssignmentInstant && cached.Timezone == timezone)
            return cached.Date;

        var zone = TimeZoneInfo.FindSystemTimeZoneById(timezone);
        var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(AssignmentInstant, zone).DateTime);
        _assignmentDate = (AssignmentInstant, timezone, date);

        return date;
    }
}