namespace Seyal.Features.Payroll.Components.Earnings;

public sealed class EarningComponentGroup : SubGroup<PayrollGroup>
{
    public EarningComponentGroup()
    {
        Configure("components/earnings", ep => { ep.Description(x => x.WithTags("Payroll Earning Components")); });
    }
}