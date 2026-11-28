using System.ComponentModel.DataAnnotations;

namespace Seyal.Domain.Enums;

public enum ImageType
{
    [Display(Name = "User Avatar", Description = "Profile avatar for an authenticated user account")]
    User,

    [Display(Name = "Organization Logo", Description = "Official brand logo for an organization workspace")]
    Organization,

    [Display(Name = "Employee Photo", Description = "Official identity badge photograph of an employee")]
    Employee,

    [Display(Name = "Contact Image", Description = "Visual portrait or avatar associated with a contact entry")]
    Contact,

    [Display(Name = "Designation Badge", Description = "Insignia or visual badge representing a job designation")]
    Designation,

    [Display(Name = "Department Icon", Description = "Visual icon representing an organizational department")]
    Department
}

public enum InvitationStatus
{
    [Display(Name = "Pending", Description = "Invitation has been dispatched and awaits recipient acceptance")]
    Pending,

    [Display(
        Name = "Accepted",
        Description = "Invitation was accepted and the user successfully joined the organization")]
    Accepted,

    [Display(Name = "Expired", Description = "Invitation link passed its validity cutoff before acceptance")]
    Expired,

    [Display(Name = "Rejected", Description = "Invitation was declined by the invited user")]
    Rejected,

    [Display(Name = "Cancelled", Description = "Invitation was rescinded or revoked by an administrator")]
    Cancelled
}

public enum ReimbursementStatus
{
    [Display(Name = "Pending Approval", Description = "Claim is awaiting verification and finance approval")]
    Pending,

    [Display(Name = "Approved", Description = "Claim verified and approved for inclusion in upcoming payroll")]
    Approved,

    [Display(Name = "Rejected", Description = "Claim has been declined due to discrepancy or missing bills")]
    Rejected
}

public enum EmployeeStatus
{
    [Display(Name = "Active", Description = "Currently employed and active in the organization")]
    Active,

    [Display(Name = "Inactive", Description = "Temporarily inactive, suspended, or placed on extended sabbatical")]
    Inactive,

    [Display(Name = "Separated", Description = "Employment terminated via resignation, superannuation, or dismissal")]
    Separated
}

public enum SeparationType
{
    [Display(Name = "Voluntary Resignation", Description = "Employee-initiated departure with notice period")]
    Resignation,

    [Display(Name = "Involuntary Termination", Description = "Organization-initiated termination or contract end")]
    Termination,

    [Display(Name = "Absconded / Abandoned", Description = "Unexplained absence exceeding statutory threshold")]
    Abscondment,

    [Display(Name = "Retirement / Superannuation", Description = "Reached standard retirement age or tenure milestone")]
    Retirement,

    [Display(Name = "Deceased", Description = "Employee demise during active employment")]
    Deceased,

    [Display(Name = "Other Separation", Description = "Other unlisted reason for employment departure")]
    Other
}

public enum FileType
{
    [Display(Name = "Image", Description = "Raster or vector graphic image file")]
    Image,

    [Display(Name = "PDF Document", Description = "Adobe Portable Document Format (PDF) document")]
    Pdf,

    [Display(Name = "Video Recording", Description = "Recorded digital video media file")]
    Video,

    [Display(Name = "Audio Recording", Description = "Recorded digital audio media file")]
    Audio
}

public enum OrganizationStatus
{
    [Display(Name = "Active", Description = "Organization workspace is active and in good operational standing")]
    Active,

    [Display(Name = "Inactive", Description = "Organization workspace is deactivated or dormant")]
    Inactive,

    [Display(
        Name = "Suspended",
        Description = "Organization workspace is suspended by an administrator")]
    Suspended,

    [Display(Name = "Deleted", Description = "Organization workspace has been soft-deleted and scheduled for archival")]
    Deleted
}

public enum AttendanceStatus
{
    [Display(
        Name = "Pending Verification",
        Description = "Awaiting timesheet manager approval or punch regularization")]
    Pending,

    [Display(Name = "Absent", Description = "No attendance logged and no approved leave on record")]
    Absent,

    [Display(Name = "Present (On-Site)", Description = "Verified on-site check-in within office geofence")]
    Present,

    [Display(
        Name = "Work From Home (WFH)",
        Description = "Approved remote working session outside designated premises")]
    WorkFromHome,

    [Display(Name = "Late Check-In", Description = "Clocked in after shift grace period cutoff")]
    Late,

    [Display(Name = "Public Holiday", Description = "Paid day off for mandatory holiday")]
    Holiday,

    [Display(Name = "Weekly Off / Rest Day", Description = "Scheduled non-working day defined by work week profile")]
    RestDay
}

public enum WfhAllocationPeriod
{
    [Display(Name = "Monthly", Description = "Quota resets every calendar month")]
    Monthly,

    [Display(Name = "Yearly", Description = "Quota resets every calendar year")]
    Yearly
}

public enum LeaveType
{
    [Display(Name = "Earned / Paid Leave (EL/PTO)", Description = "Planned vacations & personal holidays")]
    Earned,

    [Display(Name = "Sick Leave (SL)", Description = "Medical recovery & health needs")]
    Sick,

    [Display(Name = "Casual Leave (CL)", Description = "Short personal leaves & emergencies")]
    Casual,

    [Display(Name = "Parental", Description = "Statutory maternity/paternity support")]
    Parental,

    [Display(Name = "Flexible", Description = "Cultural or optional festival leaves")]
    Flexible,

    [Display(Name = "Unpaid", Description = "Approved unpaid absence")]
    Unpaid,

    [Display(Name = "Optional Holiday", Description = "Floating organization or religious observance holiday")]
    OptionalHoliday,

    [Display(Name = "Compensatory Off (Comp-Off)", Description = "Credits earned for working on weekends/holidays")]
    CompOff
}

public enum PayslipStatus
{
    [Display(Name = "Draft", Description = "Preliminary salary calculation open to adjustments and preview")]
    Draft,

    [Display(Name = "Generated", Description = "Finalized payslip generated and locked awaiting payment")]
    Generated,

    [Display(Name = "Paid", Description = "Salary has been successfully remitted and payslip published")]
    Paid,

    [Display(Name = "Cancelled", Description = "Payslip has been invalidated and removed from financial ledgers")]
    Cancelled
}

public enum PayrollRunStatus
{
    [Display(Name = "Draft", Description = "Payroll cycle calculations initialized and pending review")]
    Draft,

    [Display(Name = "Generated", Description = "All employee calculations locked and staged for disbursement")]
    Generated,

    [Display(Name = "Paid", Description = "Disbursement completed and confirmed paid for the period")]
    Paid,

    [Display(Name = "Cancelled", Description = "Payroll run aborted and discarded without disbursement")]
    Cancelled
}

public enum FilePurpose
{
    [Display(Name = "Expense Receipt", Description = "Tax invoice or bill for reimbursement claim")]
    ReimbursementProof,

    [Display(Name = "Medical / Leave Proof", Description = "Doctor certificate or supporting leave document")]
    LeaveProof,

    [Display(Name = "Tax Exemption Proof", Description = "Rent receipt, LIC premium receipt, or 80C investment proof")]
    TaxProof,

    [Display(Name = "Other Supporting Document", Description = "General or unclassified file attachment")]
    Other,

    [Display(Name = "Employment Contract", Description = "Signed employment agreement or vendor NDA")]
    Contract,

    [Display(Name = "Payslip", Description = "Historical salary slip or earnings statement from previous employer")]
    Payslip,

    [Display(Name = "Government ID Proof", Description = "Aadhaar, Passport, Voter ID, or National ID")]
    IdProof,

    [Display(Name = "General Document", Description = "Miscellaneous official record or organization document")]
    Document,

    [Display(Name = "Proof of Address", Description = "Utility bill, rental agreement, or bank statement")]
    AddressProof,

    [Display(Name = "Educational Degree / Certificate", Description = "Graduation degree, diploma, or transcript")]
    EducationalCertificate,

    [Display(Name = "Relieving / Experience Letter", Description = "Service certificate from previous employers")]
    ExperienceLetter,

    [Display(Name = "Offer & Appointment Letter", Description = "Signed offer or employment agreement")]
    OfferLetter
}

[Flags]
public enum PunchMethod
{
    [Display(Name = "Web Portal", Description = "Browser-based check-in from desktop or mobile browser")]
    Web = 1,

    [Display(Name = "Mobile App", Description = "Native mobile application punch with device location")]
    Mobile = 2,

    [Display(Name = "Biometric Device", Description = "Physical fingerprint or facial recognition hardware")]
    Biometric = 4,

    [Display(Name = "Geofenced On-Site", Description = "Enforces check-in only within verified office GPS radius")]
    Location = 8
}

public enum LeaveTransactionType
{
    [Display(Name = "Credit", Description = "Addition of days to the employee's available leave quota")]
    Credit,

    [Display(Name = "Debit", Description = "Deduction of taken or lapsed days from the employee's leave quota")]
    Debit,

    [Display(Name = "Reversal", Description = "Reinstatement of previously deducted leave days due to cancellation")]
    Reversal
}

public enum BusinessEntityType
{
    [Display(
        Name = "Individual / Consultant",
        Description = "Freelancer, independent contractor, or single practitioner")]
    Individual,

    [Display(Name = "Sole Proprietorship", Description = "Owned and operated by a single business founder")]
    Proprietorship,

    [Display(Name = "Partnership Firm", Description = "Unincorporated business owned jointly by two or more partners")]
    Partnership,

    [Display(
        Name = "Limited Liability Partnership (LLP)",
        Description = "Partnership where partners have limited liabilities")]
    Llp,

    [Display(
        Name = "Private Limited (Pvt Ltd)",
        Description = "Incorporated organization held by private individuals or venture capital")]
    PrivateLimited,

    [Display(Name = "Public Limited", Description = "Organization that offers shares to the general public")]
    PublicLimited,

    [Display(Name = "Co-Operative Society", Description = "Autonomous association of persons united voluntarily")]
    CoOperative,

    [Display(
        Name = "Registered Society",
        Description = "Association formed for social, educational, or non-profit objectives")]
    Society,

    [Display(Name = "Trust / Non-Profit", Description = "Non-governmental organization or charitable trust")]
    Trust,

    [Display(Name = "Other Structure", Description = "Other registered business entity structure")]
    Other
}

public enum AuditActionType
{
    [Display(Name = "Created", Description = "A new entity record was created")]
    Created,

    [Display(Name = "Updated", Description = "Existing entity attributes were modified")]
    Updated,

    [Display(Name = "Soft Deleted", Description = "Record marked deleted without permanent database removal")]
    SoftDeleted,

    [Display(Name = "Hard Deleted", Description = "Record permanently purged from the database")]
    HardDeleted,

    [Display(Name = "Restored", Description = "Soft-deleted record was reinstated")]
    Restored,

    [Display(Name = "Custom Action", Description = "Application-specific domain action recorded")]
    Custom,

    [Display(Name = "AI Tool Execution", Description = "Automated execution performed by an AI assistant tool")]
    AiToolExecution
}

public enum VerificationStatus
{
    [Display(Name = "Unverified", Description = "Document uploaded but awaiting inspection by HR or finance")]
    Unverified,

    [Display(Name = "Verified", Description = "Document authenticity examined and approved")]
    Verified,

    [Display(Name = "Rejected", Description = "Document rejected due to illegibility, invalid dates, or mismatch")]
    Rejected
}

public enum PublicHolidayType
{
    [Display(
        Name = "Mandatory Public Holiday",
        Description = "Organization-wide paid day off observed by all employees")]
    Mandatory,

    [Display(
        Name = "Optional / Restricted Holiday",
        Description = "Floating holiday an employee can choose from an approved cultural or festival list")]
    Optional
}

public enum DaysInMonthDivisorType
{
    [Display(Name = "Actual Days in Month", Description = "Proration divisor equals calendar days in month (28-31)")]
    ActualDays,

    [Display(Name = "Fixed Days", Description = "Proration divisor uses a uniform fixed day count (e.g. 30 days)")]
    Fixed,

    [Display(Name = "Working Days", Description = "Proration divisor uses scheduled working days excluding weekends")]
    WorkingDays
}

public enum OvertimeCompensationType
{
    [Display(Name = "Monetary Payout", Description = "Overtime hours compensated via financial addition in payroll")]
    Monetary,

    [Display(Name = "Time Off in Lieu (Comp-Off)", Description = "Overtime hours credited as compensatory leave days")]
    TimeOffInLieu,

    [Display(
        Name = "Monetary & Comp-Off",
        Description = "Combination of cash compensation and compensatory leave days")]
    Both
}

public enum PayrollComponentType
{
    [Display(Name = "Earning", Description = "Salary component paid directly to the employee")]
    Earning,

    [Display(
        Name = "Deduction",
        Description = "Voluntary or organization deduction subtracted from gross remuneration")]
    Deduction,

    [Display(
        Name = "Employer Contribution",
        Description = "Statutory or pension contribution paid directly by employer")]
    EmployerContribution,

    [Display(Name = "Tax", Description = "Income tax withholding deducted from taxable salary")]
    Tax
}

public enum TaxTreatment
{
    [Display(Name = "Pre-Tax", Description = "Deducted before calculating gross taxable income")]
    PreTax,

    [Display(Name = "Post-Tax", Description = "Deducted from take-home pay after tax calculation")]
    PostTax,

    [Display(Name = "Tax Exempt", Description = "Fully exempted from income tax computation")]
    TaxExempt
}

public enum ComponentCalculationType
{
    [Display(Name = "Flat Amount", Description = "Fixed currency amount paid per pay period")]
    FlatAmount,

    [Display(Name = "Percentage of Basic", Description = "Computed as a percentage of Basic Salary")]
    PercentageOfBasic,

    [Display(Name = "Percentage of CTC", Description = "Computed as a percentage of Annual Cost to Organization")]
    PercentageOfCtc
}

public enum SalaryProrationBehavior
{
    [Display(Name = "Apply Latest Active", Description = "Apply latest active revision rates across the full cycle")]
    ApplyLatestActive,

    [Display(
        Name = "Effective-Dated Slicing",
        Description = "Slice the month proportionally according to revision effective dates")]
    EffectiveDatedSlicing
}

public enum TaxDeclarationStatus
{
    [Display(Name = "Draft", Description = "Declaration saved as draft by employee and open for modifications")]
    Draft,

    [Display(Name = "Submitted", Description = "Declaration submitted and pending finance team review")]
    Submitted,

    [Display(Name = "Approved", Description = "Declaration accepted and factored into monthly TDS computation")]
    Approved,

    [Display(Name = "Rejected", Description = "Declaration rejected due to non-compliant proofs or amounts")]
    Rejected
}

public enum LocationTrackingMode
{
    [Display(Name = "Disabled", Description = "No location data captured; timestamp only")]
    None,

    [Display(Name = "At Punch Only", Description = "Captures coordinates solely at check-in and check-out")]
    AtPunch,

    [Display(Name = "Continuous Geofence", Description = "Periodic background pings during active work hours")]
    Continuous
}

public enum LocationPingInterval
{
    [Display(Name = "5 Minutes", Description = "Record device GPS location every 5 minutes during active shift")]
    FiveMinutes = 5,

    [Display(Name = "10 Minutes", Description = "Record device GPS location every 10 minutes during active shift")]
    TenMinutes = 10,

    [Display(Name = "15 Minutes", Description = "Record device GPS location every 15 minutes during active shift")]
    FifteenMinutes = 15,

    [Display(Name = "30 Minutes", Description = "Record device GPS location every 30 minutes during active shift")]
    ThirtyMinutes = 30,

    [Display(Name = "60 Minutes", Description = "Record device GPS location every 60 minutes during active shift")]
    SixtyMinutes = 60
}

public enum RegularizationReasonType
{
    ForgotToPunch,
    TechnicalGlitch,
    WrongPunchTime,
    OnDutyOutdoor,
    Other
}