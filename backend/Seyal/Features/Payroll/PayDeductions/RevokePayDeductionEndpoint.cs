using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.PayDeductions;

public class RevokePayDeductionRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string RevocationReason { get; set; } = string.Empty;
}

public class RevokePayDeductionEndpoint(AppDbContext dbContext,
                                        ICurrentUserService currentUser,
                                        TimeProvider timeProvider)
    : Endpoint<RevokePayDeductionRequest, PayDeductionResponse>
{
    public override void Configure()
    {
        Post("{id}/revoke");
        Group<PayDeductionGroup>();
        Definition.RequirePermission(AppPermissions.PayDeductionsManage);
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(RevokePayDeductionRequest req, CancellationToken ct)
    {
        var deduction = await dbContext.PayDeductions.AuthorizeScope(
                                           currentUser,
                                           AppPermissions.PayDeductionsManage)
                                       .Include(d => d.Employee).ThenInclude(e => e.User)
                                       .Include(d => d.Employee).ThenInclude(e => e.Branch)
                                       .Include(d => d.Employee).ThenInclude(e => e.Department)
                                       .Include(d => d.RevokedBy).ThenInclude(e => e!.User)
                                       .FirstOrDefaultAsync(d => d.Id == req.Id, ct);

        if (deduction == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (deduction.IsRevoked)
            throw new ApiException(400, "This Pay Deduction record has already been revoked.");

        if (string.IsNullOrWhiteSpace(req.RevocationReason))
            throw new ApiException(400, "A reason for revocation is required.", "RevocationReason");

        dbContext.RequireVersion(deduction, req.IfMatch);

        deduction.IsRevoked = true;
        deduction.RevokedAt = timeProvider.GetUtcNow().UtcDateTime;
        deduction.RevokedById = currentUser.EmployeeId;
        deduction.RevocationReason = req.RevocationReason;

        await dbContext.SaveChangesAsync(ct);

        await new PayDeductionRevokedEvent
        {
            OrganizationId = deduction.OrganizationId,
            BranchId = deduction.BranchId,
            EmployeeId = deduction.EmployeeId,
            DeductionId = deduction.Id,
            Date = deduction.Date,
            RevocationReason = deduction.RevocationReason
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        await Send.OkAsync(
            new()
            {
                Id = deduction.Id, EmployeeId = deduction.EmployeeId,
                EmployeeCode = deduction.Employee.EmployeeCode,
                EmployeeName = deduction.Employee.User.FirstName + " " + deduction.Employee.User.LastName,
                BranchId = deduction.BranchId,
                BranchName = deduction.BranchName,
                DepartmentId = deduction.DepartmentId,
                DepartmentName = deduction.DepartmentName,
                Date = deduction.Date, Days = deduction.Days, Reason = deduction.Reason,
                IsRevoked = deduction.IsRevoked, RevokedAt = deduction.RevokedAt,
                RevocationReason = deduction.RevocationReason, RevokedById = deduction.RevokedById,
                RevokedByName = deduction.RevokedBy != null
                                    ? deduction.RevokedBy.User.FirstName + " " + deduction.RevokedBy.User.LastName
                                    : null,
                ConcurrencyToken = deduction.xmin.ToString()
            },
            ct);
    }
}