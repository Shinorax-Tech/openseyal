namespace Seyal.Features.Payroll.ReimbursementClaims;

public sealed class ReimbursementClaimGroup : SubGroup<PayrollGroup>
{
    public ReimbursementClaimGroup()
    {
        Configure("reimbursements/claims", ep => { ep.Description(x => x.WithTags("Reimbursement Claims")); });
    }
}