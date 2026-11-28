namespace Seyal.Features.Payroll.SalaryRevisions;

public sealed class SalaryRevisionGroup : SubGroup<PayrollGroup>
{
    public SalaryRevisionGroup()
    {
        Configure("salary-revisions", ep => { ep.Description(x => x.WithTags("Salary Revisions")); });
    }
}