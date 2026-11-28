using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Services;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Sessions.Services;

internal static class AttendanceSessionBatchMutation
{
    internal static async Task<AttendanceSession?> ExecuteAsync(AppDbContext source,
                                                                ITimesheetEvaluationService evaluator,
                                                                BatchOperationResponse response,
                                                                int index,
                                                                int successStatus,
                                                                Func<AppDbContext, Task<AttendanceSession>> mutate,
                                                                CancellationToken ct)
    {
        var db = source;
        await using var item = await BatchItemSavepoint.BeginAsync(db, response, index, ct);

        try
        {
            var session = await mutate(db);
            var sync = new AttendanceTimesheetSyncService(db, new EmployeeAssignmentService(db, db.Clock), evaluator);
            await sync.RecalculateDailyTimesheetAsync(session.OrganizationId, session.EmployeeId, session.Date, ct);

            if (!await item.SaveAsync(ct))
                return null;

            response.Successful.Add(
                new()
                {
                    Index = index, Id = session.Id, Status = successStatus,
                    ConcurrencyToken = successStatus == 204 ? null : session.xmin.ToString()
                });

            return session;
        }
        catch (DbUpdateConcurrencyException)
        {
            response.Failed.Add(
                new()
                {
                    Index = index, Status = 412,
                    Errors = new() { ["IfMatch"] = ["The session or its timesheet changed concurrently."] }
                });
        }
        catch (ApiException ex)
        {
            response.Failed.Add(
                new()
                {
                    Index = index, Status = ex.StatusCode,
                    Errors = new() { [ex.PropertyName ?? "Session"] = [ex.Message] }
                });
        }

        return null;
    }

    internal static async Task<AttendanceSession> FindForUpdateAsync(AppDbContext db,
                                                                     ICurrentUserService user,
                                                                     Guid id,
                                                                     bool includeSelf,
                                                                     CancellationToken ct)
    {
        var query = db.AttendanceSessions.Managed(user, includeSelf);
        var employeeId = await query.Where(s => s.Id == id).Select(s => (Guid?)s.EmployeeId).SingleOrDefaultAsync(ct) ??
                         throw new ApiException(404, "Session not found.");
        await new EmployeeAssignmentService(db, db.Clock).LockAsync(user.OrganizationId!.Value, employeeId, ct);

        return await query.Include(s => s.Employee).SingleOrDefaultAsync(s => s.Id == id, ct) ??
               throw new ApiException(404, "Session not found.");
    }

    internal static void BindToken(AppDbContext db, AttendanceSession session, string token)
    {
        if (!ConcurrencyTokenHelper.TryParseHeader(token, out var xmin))
            throw new ApiException(400, "Invalid concurrency token format.");
        if (session.xmin != xmin)
            throw new ApiException(412, "The attendance session changed concurrently.");

        db.Entry(session).Property(s => s.xmin).OriginalValue = xmin;
    }
}