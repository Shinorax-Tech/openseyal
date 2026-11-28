using Seyal.Data;
using Seyal.Features.Common.Lookups;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.ReimbursementClaims;

public sealed class GetMyReimbursementComponentOptionsRequest : GridifyQuery
{
    public bool? IsFbpComponent { get; set; }
}

public sealed class GetMyReimbursementComponentOptionsEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetMyReimbursementComponentOptionsRequest, Paging<LookupOption>>
{
    public override void Configure()
    {
        Get("me/component-options");
        Group<ReimbursementClaimGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetMyReimbursementComponentOptionsRequest req, CancellationToken ct)
    {
        var components = ReimbursementClaimQueries.ClaimableComponents(db, user.OrganizationId!.Value);
        if (req.IsFbpComponent is { } isFbpComponent)
            components = components.Where(c => c.IsFbpComponent == isFbpComponent);

        var choices = await components.AsNoTracking()
                                      .OrderBy(c => c.DisplayName).ThenBy(c => c.Id)
                                      .Select(c => new LookupOption { Id = c.Id, Name = c.DisplayName })
                                      .GridifyAsync(req, ct);

        await Send.OkAsync(choices, ct);
    }
}