namespace Seyal.Features.Payroll;

public sealed class PayrollGroup : Group
{
    public PayrollGroup()
    {
        Configure("payroll", ep => { ep.Description(x => x.WithTags("Payroll")); });
    }
}