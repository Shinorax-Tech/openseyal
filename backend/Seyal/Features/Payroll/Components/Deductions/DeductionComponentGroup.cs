namespace Seyal.Features.Payroll.Components.Deductions;

public sealed class DeductionComponentGroup : SubGroup<PayrollGroup>
{
    public DeductionComponentGroup()
    {
        Configure("components/deductions", ep => { ep.Description(x => x.WithTags("Payroll Deduction Components")); });
    }
}