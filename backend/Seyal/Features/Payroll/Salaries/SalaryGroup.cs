namespace Seyal.Features.Payroll.Salaries;

public sealed class SalaryGroup : SubGroup<PayrollGroup>
{
    public SalaryGroup()
    {
        Configure("salaries", ep => { ep.Description(x => x.WithTags("Salaries & Compensation")); });
    }
}