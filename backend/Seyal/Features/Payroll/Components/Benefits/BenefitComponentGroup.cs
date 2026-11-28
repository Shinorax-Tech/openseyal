namespace Seyal.Features.Payroll.Components.Benefits;

public sealed class BenefitComponentGroup : SubGroup<PayrollGroup>
{
    public BenefitComponentGroup()
    {
        Configure("components/benefits", ep => { ep.Description(x => x.WithTags("Payroll Benefit Components")); });
    }
}