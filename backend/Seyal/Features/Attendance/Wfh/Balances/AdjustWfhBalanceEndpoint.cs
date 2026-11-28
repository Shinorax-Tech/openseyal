using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Wfh;

public class AdjustWfhBalanceRequest
{
    public Guid EmployeeId { get; set; }
    public decimal Days { get; set; }
}

public class AdjustWfhBalanceValidator : Validator<AdjustWfhBalanceRequest>
{
    public AdjustWfhBalanceValidator()
    {
        RuleFor(r => r.EmployeeId).NotEmpty();
        RuleFor(r => r.Days).NotEqual(0).PrecisionScale(18, 2, true);
    }
}

public class AdjustWfhBalanceEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<AdjustWfhBalanceRequest, WfhBalanceDirectoryResponse>
{
    public override void Configure()
    {
        Post("balances/{employeeId}/adjust");
        Group<WfhGroup>();
        Definition.RequirePermission(AppPermissions.AttendanceManage);
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(AdjustWfhBalanceRequest r, CancellationToken ct)
    {
        var token = HttpContext.Request.Headers.IfMatch.ToString();

        if (string.IsNullOrWhiteSpace(token))
            throw new ApiException(400, "The directory row's adjustment token is required in If-Match.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Shared with submissions and assignment changes, including first-time balance creation.
        await db.Database.ExecuteSqlAsync(
            $"""SELECT 1 FROM "Employees" WHERE "Id" = {r.EmployeeId} AND "OrganizationId" = {user.OrganizationId!.Value} FOR UPDATE""",
            ct);
        var row = await WfhBalanceDirectory.Query(db, user, true)
                                           .FirstOrDefaultAsync(e => e.EmployeeId == r.EmployeeId, ct) ??
                  throw new ApiException(404, "Employee not found.");

        if (row.Eligibility != WfhEligibility.Eligible)
            throw new ApiException(409, "An enabled WFH policy is required to adjust the balance.");

        WfhBalanceDirectory.Complete(row);

        if (token != row.AdjustmentToken && token != $"\"{row.AdjustmentToken}\"")
            throw new ApiException(412, "The WFH balance snapshot changed. Refresh the employee row and try again.");

        WfhBalance balance;

        if (row.BalanceId.HasValue)
        {
            balance = await db.WfhBalances.SingleAsync(b => b.Id == row.BalanceId, ct);
            db.RequireVersion(balance, row.BalanceVersion);
        }
        else
        {
            balance = new()
            {
                OrganizationId = user.OrganizationId.Value, EmployeeId = r.EmployeeId, Period = row.Period!.Value,
                PeriodStart = row.PeriodStart!.Value, PeriodEnd = row.PeriodEnd!.Value
            };
            db.WfhBalances.Add(balance);
        }
        balance.AllottedDays = row.AllottedDays!.Value;

        if (balance.AvailableDays + r.Days < 0)
            throw new ApiException(409, "The adjustment would make available WFH days negative.");

        balance.AdjustmentDays += r.Days;
        await db.SaveChangesAsync(ct);
        row = await WfhBalanceDirectory.Query(db, user, true)
                                       .SingleAsync(e => e.EmployeeId == r.EmployeeId, ct);
        WfhBalanceDirectory.Complete(row);
        await tx.CommitAsync(ct);
        await Send.OkAsync(row, ct);
    }
}