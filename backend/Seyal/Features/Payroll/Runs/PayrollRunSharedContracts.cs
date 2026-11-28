using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.Runs;

[ApiResource("PayrollRuns")]
public class PayrollRunResponse
{
    public CurrencyCode Currency { get; set; } = CurrencyCode.XXX;
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid? PayScheduleId { get; set; }
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public DateOnly PayPeriodStart { get; set; }
    public DateOnly PayPeriodEnd { get; set; }
    public PayrollRunStatus Status { get; set; }
    public int TotalEmployeesProcessed { get; set; }
    public decimal TotalGrossPay { get; set; }
    public decimal TotalDeductions { get; set; }
    public decimal TotalNetPay { get; set; }
    public DateTime CreatedAt { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}