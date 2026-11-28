using Seyal.Data;
using Seyal.Features.Approvals;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Resignations;

public class GetMyResignationEndpoint(AppDbContext db,
                                      ICurrentUserService user,
                                      IStorageService storageService)
    : Endpoint<ResignationIdRequest, ResignationResponse>
{
    public override void Configure()
    {
        Get("me/{id}");
        Group<ResignationsGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(ResignationIdRequest req, CancellationToken ct)
    {
        var query = db.ResignationRequests.Where(r => r.EmployeeId == user.EmployeeId);
        var response = await query.AsNoTracking().Where(r => r.Id == req.Id)
                                  .Select(ResignationResponse.Projection(storageService.PublicCdnPrefix))
                                  .SingleOrDefaultAsync(ct);

        if (response == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }
        await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, response), ct);
    }
}