namespace Seyal.Features.Payroll.Runs;

public sealed class PayrollRunGroup : SubGroup<PayrollGroup>
{
    public PayrollRunGroup()
    {
        Configure("runs", ep => { ep.Description(x => x.WithTags("Payroll Runs")); });
    }
}