namespace Seyal.Features.Payroll.Adjustments;

public sealed class PayrollAdjustmentGroup : SubGroup<PayrollGroup>
{
    public PayrollAdjustmentGroup()
    {
        Configure("adjustments", ep => { ep.Description(x => x.WithTags("Payroll Adjustments")); });
    }
}