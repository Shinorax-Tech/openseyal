using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.PayDeductions;

public class DeletePayDeductionRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeletePayDeductionEndpoint(AppDbContext dbContext,
                                        ICurrentUserService currentUser) : Endpoint<DeletePayDeductionRequest>
{
    public override void Configure()
    {
        Delete("{id}");
        Group<PayDeductionGroup>();
        Definition.RequirePermission(AppPermissions.PayDeductionsManage);
    }

    public override async Task HandleAsync(DeletePayDeductionRequest req, CancellationToken ct)
    {
        var deduction = await dbContext.PayDeductions
                                       .AuthorizeScope(
                                           currentUser,
                                           AppPermissions.PayDeductionsManage)
                                       .FirstOrDefaultAsync(d => d.Id == req.Id, ct);

        if (deduction == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(deduction, req.IfMatch);

        dbContext.PayDeductions.Remove(deduction);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}