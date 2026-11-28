using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Entities.Statutory;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Entities;

public class Organization : BaseEntity, ICanSoftDelete
{
    public string Name { get; set; } = string.Empty;
    public string Timezone { get; set; } = "UTC";
    public long AuthorizationRevision { get; set; }
    public string? LegalName { get; set; }
    public string? RegistrationNumber { get; set; }
    public string? EmailDomain { get; set; }
    public BusinessEntityType Type { get; set; }
    public OrganizationStatus Status { get; set; } = OrganizationStatus.Active;
    public string? IndustryType { get; set; }
    public string? GstNumber { get; set; }
    public string? PanNumber { get; set; }
    public string? Website { get; set; }

    // Foreign Keys
    public Guid OwnerId { get; set; }
    public User Owner { get; set; } = null!;

    // Navigations
    public Contact? Contact { get; set; }
    public Address? Address { get; set; }
    public ICollection<User> Users { get; set; } = [];
    public ICollection<AttendancePolicy> AttendancePolicies { get; set; } = [];
    public ICollection<Employee> Employees { get; set; } = [];
    public ICollection<Department> Departments { get; set; } = [];
    public ICollection<Designation> Designations { get; set; } = [];
    public ProfileImage? ProfileImage { get; set; }
    public ICollection<Invitation> Invitations { get; set; } = [];
    public ICollection<LeaveRequest> LeaveRequests { get; set; } = [];
    public ICollection<File> Files { get; set; } = [];
    public ICollection<TimeSheet> TimeSheets { get; set; } = [];
    public ICollection<AttendanceSession> AttendanceSessions { get; set; } = [];
    public ICollection<PaySlip> PaySlips { get; set; } = [];
    public ICollection<Salary> Salaries { get; set; } = [];
    public ICollection<LeaveBalance> LeaveBalances { get; set; } = [];
    public ICollection<LeaveTransaction> LeaveTransactions { get; set; } = [];
    public ICollection<AuditLog> AuditLogs { get; set; } = [];
    public ICollection<PublicHoliday> PublicHolidays { get; set; } = [];
    public ICollection<Shift> Shifts { get; set; } = [];
    public ICollection<BankDetail> BankDetails { get; set; } = [];
    public ICollection<PayrollRun> PayrollRuns { get; set; } = [];
    public ICollection<Role> Roles { get; set; } = [];
    public ICollection<Branch> Branches { get; set; } = [];
    public ICollection<BranchEmployeeCodeSequence> BranchEmployeeCodeSequences { get; set; } = [];
    public ICollection<EmployeeSeparation> EmployeeSeparations { get; set; } = [];
    public ICollection<PayDeduction> PayDeductions { get; set; } = [];
    public ICollection<WorkWeekProfile> WorkWeekProfiles { get; set; } = [];

    // Payroll Navigations
    public ICollection<EarningComponent> EarningComponents { get; set; } = [];
    public ICollection<ReimbursementComponent> ReimbursementComponents { get; set; } = [];
    public ICollection<BenefitComponent> BenefitComponents { get; set; } = [];
    public ICollection<DeductionComponent> DeductionComponents { get; set; } = [];
    public ICollection<EpfConfiguration> EpfConfigurations { get; set; } = [];
    public ICollection<EsiConfiguration> EsiConfigurations { get; set; } = [];
    public ICollection<ProfessionalTaxConfiguration> ProfessionalTaxConfigurations { get; set; } = [];
    public ICollection<LabourWelfareFundConfiguration> LabourWelfareFundConfigurations { get; set; } = [];
    public ICollection<OrganisationTaxDetail> OrganisationTaxDetails { get; set; } = [];
    public ICollection<PaySchedule> PaySchedules { get; set; } = [];
    public ICollection<SalaryRevision> SalaryRevisions { get; set; } = [];
    public ICollection<EmployeeFbpDeclaration> EmployeeFbpDeclarations { get; set; } = [];
    public ICollection<InvestmentDeclaration> InvestmentDeclarations { get; set; } = [];
    public ICollection<ReimbursementClaim> ReimbursementClaims { get; set; } = [];
    public DateTime? DeletedAt { get; set; }
}