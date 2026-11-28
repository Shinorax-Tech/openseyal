namespace Seyal.Features.Payroll.Components.Reimbursements;

public sealed class ReimbursementComponentGroup : SubGroup<PayrollGroup>
{
    public ReimbursementComponentGroup()
    {
        Configure(
            "components/reimbursements",
            ep => { ep.Description(x => x.WithTags("Payroll Reimbursement Components")); });
    }
}