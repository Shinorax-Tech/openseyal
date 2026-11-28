namespace Seyal.Features.Payroll.PayDeductions;

public sealed class PayDeductionGroup : SubGroup<PayrollGroup>
{
    public PayDeductionGroup()
    {
        Configure("pay-deductions", ep => { ep.Description(x => x.WithTags("Pay Deductions (LOP)")); });
    }
}