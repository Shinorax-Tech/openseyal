namespace Seyal.Features.Payroll.Statutory;

public sealed class StatutoryGroup : SubGroup<PayrollGroup>
{
    public StatutoryGroup()
    {
        Configure("statutory", ep => { ep.Description(x => x.WithTags("Statutory Configurations")); });
    }
}