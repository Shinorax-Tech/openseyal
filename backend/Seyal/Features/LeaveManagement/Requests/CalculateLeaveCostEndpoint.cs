using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Requests;

public class CalculateLeaveCostRequest
{
    [QueryParam]
    public DateOnly StartDate { get; set; }

    [QueryParam]
    public DateOnly EndDate { get; set; }

    [QueryParam]
    public LeaveType Type { get; set; }

    [QueryParam]
    public bool IsHalfDay { get; set; }
}

public class LeaveCostDayBreakdown
{
    public DateOnly Date { get; set; }
    public decimal Cost { get; set; }
    public string Reason { get; set; } = string.Empty;
}

public class CalculateLeaveCostResponse
{
    public decimal TotalDeductibleDays { get; set; }
    public List<LeaveCostDayBreakdown> Days { get; set; } = [];
}

public class CalculateLeaveCostEndpoint(AppDbContext dbContext,
                                        ICurrentUserService currentUser,
                                        RequestDayAllocationService allocations)
    : Endpoint<CalculateLeaveCostRequest, CalculateLeaveCostResponse>
{
    public override void Configure()
    {
        Get("requests/calculate");
        Group<LeaveGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CalculateLeaveCostRequest req, CancellationToken ct)
    {
        if (req.EndDate < req.StartDate)
            throw new ApiException(400, "EndDate cannot be earlier than StartDate.");

        if (req.IsHalfDay && req.StartDate != req.EndDate)
            throw new ApiException(400, "Half-day leaves can only be requested for a single date.");

        if (!await dbContext.Employees.AsNoTracking().AnyAsync(e => e.Id == currentUser.EmployeeId, ct))
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var result = new LeaveCalculationResult();
        await allocations.CalculateAsync(
            currentUser.OrganizationId!.Value,
            currentUser.EmployeeId!.Value,
            req.StartDate,
            req.EndDate,
            req.IsHalfDay,
            req.Type,
            ct,
            result);

        await Send.OkAsync(
            new()
            {
                TotalDeductibleDays = result.TotalDeductibleDays,
                Days = result.Days.Select(day => new LeaveCostDayBreakdown
                {
                    Date = day.Date, Cost = day.Cost, Reason = day.Reason
                }).ToList()
            },
            ct);
    }
}