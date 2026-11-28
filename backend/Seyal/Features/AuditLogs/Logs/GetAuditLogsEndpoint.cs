using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.AuditLogs.Logs;

public class GetAuditLogsRequest : GridifyQuery { }

public class GetAuditLogsEndpoint(AppDbContext dbContext,
                                  ICurrentUserService currentUser)
    : Endpoint<GetAuditLogsRequest, Paging<AuditLogResponse>>
{
    public override void Configure()
    {
        Get("");
        Group<AuditLogGroup>();
        Policies(AppPermissions.AuditLogsRead);
    }

    public override async Task HandleAsync(GetAuditLogsRequest req, CancellationToken ct)
    {
        var query = dbContext.AuditLogs.AuthorizeScope(currentUser, AppPermissions.AuditLogsRead)
                             .AsNoTracking()
                             .Select(a => new AuditLogResponse
                             {
                                 Id = a.Id,
                                 EmployeeId = a.EmployeeId,
                                 EmployeeName = a.Employee != null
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
                             });

        var result = await query.GridifyAsync(req, ct);

        await Send.OkAsync(result, ct);
    }
}