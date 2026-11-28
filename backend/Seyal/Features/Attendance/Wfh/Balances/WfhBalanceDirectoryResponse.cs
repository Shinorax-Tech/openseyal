using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using Seyal.Domain.Enums;

namespace Seyal.Features.Attendance.Wfh;

public enum WfhEligibility
{
    Eligible,
    [Display(Name = "No policy")] NoPolicy,
    [Display(Name = "Policy disabled")] PolicyDisabled
}

[ApiResource("WfhBalances", Operations = ApiOps.Read)]
public class WfhBalanceDirectoryResponse
{
    [ApiField(Sortable = true)]
    public Guid EmployeeId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? EmployeeCode { get; set; }

    public string EmployeeName { get; set; } = "";

    [JsonIgnore(Condition = JsonIgnoreCondition.Never), ApiField(Sortable = true)]
    public Guid? BranchId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? BranchName { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never), ApiField(Sortable = true)]
    public Guid? DepartmentId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? DepartmentName { get; set; }

    public WfhEligibility Eligibility { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public Guid? PolicyId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public WfhAllocationPeriod? Period { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateOnly? PeriodStart { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public DateOnly? PeriodEnd { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public Guid? BalanceId { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public decimal? AllottedDays { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public decimal? AdjustmentDays { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public decimal? UsedDays { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public decimal? PendingDays { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public decimal? AvailableDays { get; set; }

    [ApiField(Ignore = true)]
    public bool CanAdjust { get; set; }

    [ApiField(Ignore = true), JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? AdjustDenialReason { get; set; }

    [ApiField(Ignore = true), JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? AdjustmentToken { get; set; }

    [JsonIgnore, ApiField(Ignore = true)]
    public Guid OrganizationId { get; set; }

    [JsonIgnore, ApiField(Ignore = true)]
    public string? PolicyVersion { get; set; }

    [JsonIgnore, ApiField(Ignore = true)]
    public string? BalanceVersion { get; set; }
}