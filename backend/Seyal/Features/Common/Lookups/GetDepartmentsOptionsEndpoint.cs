using Seyal.Data;
using Seyal.Features.CoreHR;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Common.Lookups;

public sealed class GetDepartmentsOptionsEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<LookupRequest, Paging<LookupOption>>
{
    public override void Configure()
    {
        Get("lookups/departments");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(LookupRequest req, CancellationToken ct)
        => await Send.OkAsync(
               await LookupQueries.PageAsync(LookupQueries.Choices(db, user, req, "departments"), req, ct),
               ct);
}