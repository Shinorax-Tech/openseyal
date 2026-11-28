namespace Seyal.Features.Payroll.PaySchedules;

public sealed class PayScheduleGroup : SubGroup<PayrollGroup>
{
    public PayScheduleGroup()
    {
        Configure("pay-schedules", ep => { ep.Description(x => x.WithTags("Pay Schedules")); });
    }
}