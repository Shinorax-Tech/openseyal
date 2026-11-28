using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.PayDeductions;

public class RestorePayDeductionRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestorePayDeductionEndpoint(AppDbContext dbContext,
                                         ICurrentUserService currentUser)
    : Endpoint<RestorePayDeductionRequest, PayDeductionResponse>
{
    public override void Configure()
    {
        Post("{id}/restore");
        Group<PayDeductionGroup>();
        Definition.RequirePermission(AppPermissions.PayDeductionsManage);
    }

    public override async Task HandleAsync(RestorePayDeductionRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var query = dbContext.PayDeductions.AuthorizeScope(currentUser, AppPermissions.PayDeductionsManage)
                             .IgnoreQueryFilters(["SoftDelete"])
                             .Where(d => d.Id == req.Id && d.DeletedAt != null);
        var employeeId = await query.Select(d => (Guid?)d.EmployeeId).SingleOrDefaultAsync(ct);
        if (employeeId.HasValue)
            await PayDeductionCap.LockEmployeeAsync(dbContext, currentUser.OrganizationId!.Value, employeeId.Value, ct);

        var deduction = employeeId.HasValue ? await query.SingleOrDefaultAsync(ct) : null;

        if (deduction == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(deduction, req.IfMatch);

        if (!deduction.IsRevoked)
        {
            var activeDays = await PayDeductionCap.GetActiveDaysAsync(
                                 dbContext,
                                 deduction.EmployeeId,
                                 deduction.Date,
                                 deduction.Id,
                                 ct);

            if (activeDays + deduction.Days > 1m)
            {
                throw new ApiException(
                    409,
                    $"Cannot restore: The total active Pay Deduction for {deduction.Date} would exceed 1.0 day. Current active: {activeDays}.");
            }
        }

        deduction.DeletedAt = null;
        await dbContext.SaveChangesAsync(ct);

        var response = await dbContext.PayDeductions
                                      .IgnoreQueryFilters(["SoftDelete"])
                                      .Where(d => d.Id == deduction.Id)
                                      .Select(PayDeductionResponse.Projection).SingleAsync(ct);
        await transaction.CommitAsync(ct);
        await Send.OkAsync(response, ct);
    }
}