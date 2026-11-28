using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services;

public sealed record DefaultOrganizationPolicies(List<LeavePolicy> LeavePolicies,
                                                 WfhPolicy WfhPolicy,
                                                 AttendancePolicy AttendancePolicy,
                                                 OvertimePolicy OvertimePolicy,
                                                 ResignationPolicy ResignationPolicy,
                                                 List<ApprovalConfiguration> ApprovalConfigurations,
                                                 WorkWeekProfile WorkWeekProfile,
                                                 Shift Shift,
                                                 List<OnboardingTemplate> OnboardingTemplates);

public static class OrganizationPolicySeederService
{
    public static DefaultOrganizationPolicies GetDefaultPoliciesForOrganization(Guid organizationId)
    {
        var leavePolicies = new List<LeavePolicy>
        {
            new()
            {
                OrganizationId = organizationId,
                Type = LeavePolicyType.Casual,
                AccrualRate = 12m,
                Frequency = AccrualFrequency.Yearly,
                MaxBalance = 12m,
                MaxCarryForward = 0m,
                ResetMonth = 4
            },
            new()
            {
                OrganizationId = organizationId,
                Type = LeavePolicyType.Sick,
                AccrualRate = 3m,
                Frequency = AccrualFrequency.Yearly,
                MaxBalance = 3m,
                MaxCarryForward = 0m,
                ResetMonth = 4
            }
        };

        var wfhPolicy = new WfhPolicy
        {
            OrganizationId = organizationId,
            IsEnabled = true,
            Period = WfhAllocationPeriod.Yearly,
            ResetMonth = 4,
            AllottedDays = 15m,
            AllowHalfDay = true,
            MinimumNoticeDays = 1,
            AllowConsecutiveDaysLimit = 5,
            RequireManagerApproval = true
        };

        var attendancePolicy = new AttendancePolicy
        {
            OrganizationId = organizationId,
            FullDayHours = 8m,
            HalfDayHours = 4m,
            OvertimeHours = 8m,
            AllowedPunchMethods = PunchMethod.Web | PunchMethod.Mobile,
            RequireLocationVerification = false,
            AllowEmployeeRegularization = true,
            TrackingMode = LocationTrackingMode.None,
            LocationPingIntervalMinutes = null,
            AutoCheckoutOnMissingPings = false
        };

        var overtimePolicy = new OvertimePolicy
        {
            OrganizationId = organizationId,
            IsEnabled = false,
            CompensationType = OvertimeCompensationType.TimeOffInLieu,
            PayoutMultiplier = 1.5m,
            MinimumMinutesToQualify = 30,
            MaxOvertimeHoursPerMonth = 40m
        };

        var resignationPolicy = new ResignationPolicy
        {
            OrganizationId = organizationId,
            RequiredNoticeDays = 30
        };

        var approvalConfigurations = new List<ApprovalConfiguration>
        {
            new()
            {
                OrganizationId = organizationId,
                RequestType = ApprovalRequestType.Leave,
                RequireSupervisors = true,
                RequireParentDesignation = false
            },
            new()
            {
                OrganizationId = organizationId,
                RequestType = ApprovalRequestType.Wfh,
                RequireSupervisors = true,
                RequireParentDesignation = false
            },
            new()
            {
                OrganizationId = organizationId,
                RequestType = ApprovalRequestType.AttendanceRegularization,
                RequireSupervisors = true,
                RequireParentDesignation = false
            },
            new()
            {
                OrganizationId = organizationId,
                RequestType = ApprovalRequestType.Resignation,
                RequireSupervisors = true,
                RequireParentDesignation = false
            }
        };

        var workWeekProfile = new WorkWeekProfile
        {
            OrganizationId = organizationId,
            Name = "Standard Work Week",
            Description = "Monday to Friday; Saturday and Sunday off.",
            Monday = [1, 2, 3, 4, 5],
            Tuesday = [1, 2, 3, 4, 5],
            Wednesday = [1, 2, 3, 4, 5],
            Thursday = [1, 2, 3, 4, 5],
            Friday = [1, 2, 3, 4, 5],
            Saturday = [],
            Sunday = []
        };

        var shift = new Shift
        {
            OrganizationId = organizationId,
            Name = "General Shift",
            StartTime = new(9, 0),
            EndTime = new(18, 0),
            WorkingPeriods =
            [
                new()
                {
                    StartTime = new(9, 0),
                    StartDayOffset = 0,
                    EndTime = new(18, 0),
                    EndDayOffset = 0
                }
            ],
            ExpectedMinutes = null,
            CheckoutGraceMinutes = 120,
            MaximumOpenMinutes = 1440,
            GracePeriodMinutes = 15,
            IsFlexibleHours = false,
            IsRemoteAllowed = true
        };

        var onboardingTemplates = new List<OnboardingTemplate>
        {
            new()
            {
                OrganizationId = organizationId,
                Name = "Default Offer Letter",
                Type = OnboardingTemplateType.OfferLetter,
                SubjectTemplate = "Offer of Employment - {{ Offer.RoleTitle }} at {{ Organization.Name }}",
                BodyTemplate =
                    "<p>Dear {{ Candidate.FirstName }},</p>" +
                    "<p>We are pleased to offer you the position of <strong>{{ Offer.RoleTitle }}</strong> in the {{ Offer.Department }} department at {{ Offer.Branch }} with <strong>{{ Organization.Name }}</strong>, with a proposed joining date of {{ Offer.JoiningDate }}.</p>" +
                    "{{ SalaryTable }}" +
                    "<p>Please review your offer and complete your pre-onboarding details using the candidate portal: <a href=\"{{ MagicPortalUrl }}\">Open Candidate Portal</a>.</p>" +
                    "<p>Regards,<br/>{{ Organization.Name }}</p>",
                IsDefault = true
            },
            new()
            {
                OrganizationId = organizationId,
                Name = "Default Joining Letter",
                Type = OnboardingTemplateType.JoiningLetter,
                SubjectTemplate = "Joining Letter - {{ Offer.RoleTitle }} at {{ Organization.Name }}",
                BodyTemplate =
                    "<p>Dear {{ Candidate.FirstName }},</p>" +
                    "<p>Welcome to <strong>{{ Organization.Name }}</strong>! We are delighted to confirm your appointment as <strong>{{ Offer.RoleTitle }}</strong> in the {{ Offer.Department }} department at {{ Offer.Branch }}, starting on {{ Offer.JoiningDate }}.</p>" +
                    "{{ SalaryTable }}" +
                    "<p>You can access your onboarding portal here: <a href=\"{{ MagicPortalUrl }}\">Open Candidate Portal</a>.</p>" +
                    "<p>Regards,<br/>{{ Organization.Name }}</p>",
                IsDefault = true
            }
        };

        return new(
            leavePolicies,
            wfhPolicy,
            attendancePolicy,
            overtimePolicy,
            resignationPolicy,
            approvalConfigurations,
            workWeekProfile,
            shift,
            onboardingTemplates);
    }
}