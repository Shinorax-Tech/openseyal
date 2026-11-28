namespace Seyal.Features.Payroll.Payslips;

public sealed class PayslipGroup : SubGroup<PayrollGroup>
{
    public PayslipGroup()
    {
        Configure("payslips", ep => { ep.Description(x => x.WithTags("Payslips")); });
    }
}