namespace Seyal.Features.Payroll.TaxDeclarations;

public sealed class TaxDeclarationGroup : SubGroup<PayrollGroup>
{
    public TaxDeclarationGroup()
    {
        Configure("tax-declarations", ep => { ep.Description(x => x.WithTags("Tax Declarations & POI")); });
    }
}