namespace Seyal.Features.Payroll.FbpDeclarations;

public sealed class FbpDeclarationGroup : SubGroup<PayrollGroup>
{
    public FbpDeclarationGroup()
    {
        Configure("fbp", ep => { ep.Description(x => x.WithTags("FBP Declarations")); });
    }
}