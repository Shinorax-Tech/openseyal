using Npgsql;
using Seyal.Data;
using Seyal.Domain.Services;
using Seyal.Features.Approvals;
using Seyal.Features.Common.Services;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Resignations;

public class WithdrawMyResignationEndpoint(AppDbContext db,
                                           ICurrentUserService user,
                                           TimeProvider clock,
                                           ITimezoneService timezone,
                                           IAttendanceTimesheetSyncService timesheetSync,
                                           IStorageService storageService)
    : Endpoint<WithdrawMyResignationRequest, ResignationResponse>
{
    public override void Configure()
    {
        Post("me/{id}/withdraw");
        Group<ResignationsGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(WithdrawMyResignationRequest req, CancellationToken ct)
    {
        try
        {
            var request = await ResignationWorkflow.WithdrawAsync(
                              db,
                              user,
                              clock,
                              timezone,
                              timesheetSync,
                              req,
                              ct);
            var response = await db.ResignationRequests.AsNoTracking().Where(r => r.Id == request.Id)
                                   .Select(ResignationResponse.Projection(storageService.PublicCdnPrefix))
                                   .SingleAsync(ct);
            await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, response), ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation
                                           })
        {
            throw new ApiException(409, "An active resignation or settlement already exists.");
        }
    }
}