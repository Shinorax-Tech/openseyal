namespace Seyal.Domain.Entities.Approvals;

public enum ApprovalRequestType
{
    Leave,
    Wfh,
    AttendanceRegularization,
    ReimbursementClaim,
    Resignation
}

public enum ApprovalPurpose
{
    Submission,
    Withdrawal
}

public enum ApprovalStepSource
{
    DirectSupervisor,
    ParentDesignation,
    ExplicitApprover,
    HrAdminOverride
}

public enum ApprovalStepStatus
{
    Pending,
    Approved,
    Rejected,
    Cancelled
}

public enum ApprovalRoundStatus
{
    Pending,
    Approved,
    Rejected,
    Cancelled
}

public class ApprovalConfiguration : BaseEntity, ICanSoftDelete, IOrgScoped
{
    public Employee? Employee { get; set; }
    public Department? Department { get; set; }
    public Branch? Branch { get; set; }
    public ApprovalRequestType RequestType { get; set; }
    public bool RequireSupervisors { get; set; } = true;
    public SupervisorType? SupervisorFilter { get; set; }
    public bool RequireParentDesignation { get; set; } = true;
    public List<Guid> AdditionalApproverEmployeeIds { get; set; } = [];
    public Guid OrganizationId { get; set; }
    public DateTime? DeletedAt { get; set; }
    public Guid? EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? BranchId { get; set; }
}