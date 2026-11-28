using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.AuditLogs.Logs;

public class GetAuditLogRequest
{
    public Guid Id { get; set; }
}

public class GetAuditLogEndpoint(AppDbContext dbContext,
                                 ICurrentUserService currentUser)
    : Endpoint<GetAuditLogRequest, AuditLogResponse>
{
    public override void Configure()
    {
        Get("{id}");
        Group<AuditLogGroup>();
        Policies(AppPermissions.AuditLogsRead);
    }

    public override async Task HandleAsync(GetAuditLogRequest req, CancellationToken ct)
    {
        var auditLog = await dbContext.AuditLogs.AuthorizeScope(currentUser, AppPermissions.AuditLogsRead)
                                      .AsNoTracking()
                                      .Where(a => a.Id == req.Id)
                                      .Select(a => new AuditLogResponse
                                      {
                                          Id = a.Id,
                                          EmployeeId = a.EmployeeId,
                                          EmployeeName =
                                              a.Employee != null
                                                  ? a.Employee.User.FirstName + " " + a.Employee.User.LastName
                                                  : null,
                                          UserId = a.UserId,
                                          UserName = a.User != null ? a.User.FirstName + " " + a.User.LastName : null,
                                          ActionType = a.ActionType,
                                          Summary = a.Summary,
                                          EntityId = a.EntityId,
                                          EntityType = a.EntityType,
                                          Changes = a.Changes,
                                          CreatedAt = a.CreatedAt
                                      })
                                      .FirstOrDefaultAsync(ct);

        if (auditLog == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await Send.OkAsync(auditLog, ct);
    }
}