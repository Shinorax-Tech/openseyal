using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Sessions;

public class GetSessionRequest
{
    public Guid Id { get; set; }
}

public class GetSessionEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<GetSessionRequest, SessionResponse>
{
    public override void Configure()
    {
        Get("attendance/sessions/{id}");
        Group<AttendanceGroup>();
    }

    public override async Task HandleAsync(GetSessionRequest req, CancellationToken ct)
    {
        if (currentUser.EmployeeId == null)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var response = await dbContext.AttendanceSessions.AuthorizeScope(
                                          currentUser,
                                          AppPermissions.AttendanceRead,
                                          true,
                                          true)
                                      .AsNoTracking()
                                      .Where(s => s.Id == req.Id)
                                      .Select(SessionResponse.Projection)
                                      .FirstOrDefaultAsync(ct);

        if (response == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        await SessionAccess.PopulateAsync(dbContext, currentUser, HttpContext.User, [response], ct);
        await Send.OkAsync(response, ct);
    }
}