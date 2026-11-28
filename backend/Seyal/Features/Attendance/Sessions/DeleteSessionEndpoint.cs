using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Common.Services;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Sessions;

public class DeleteSessionRequest
{
    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public Guid Id { get; set; }
}

public class DeleteSessionEndpoint(AppDbContext dbContext,
                                   IAuditLoggerService auditLogger,
                                   IAttendanceTimesheetSyncService timesheetSync,
                                   ICurrentUserService currentUser,
                                   IEmployeeAssignmentService employeeAssignmentService)
    : Endpoint<DeleteSessionRequest, object, DeleteSessionMapper>
{
    public override void Configure()
    {
        Delete("attendance/sessions/{id}");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(DeleteSessionRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var ownerId = await dbContext.AttendanceSessions
                                     .Managed(currentUser)
                                     .Where(s => s.Id == req.Id).Select(s => (Guid?)s.EmployeeId)
                                     .SingleOrDefaultAsync(ct);

        if (ownerId.HasValue)
        {
            await employeeAssignmentService.LockAsync(
                currentUser.OrganizationId!.Value,
                ownerId.Value,
                ct);
        }
        var session = await dbContext.AttendanceSessions.Managed(currentUser)
                                     .Include(s => s.Employee).ThenInclude(e => e.Shift)
                                     .Include(s => s.Employee).ThenInclude(e => e.WorkWeekProfile)
                                     .Include(s => s.Employee).ThenInclude(e => e.Branch)
                                     .ThenInclude(b => b!.WorkWeekProfile)
                                     .FirstOrDefaultAsync(s => s.Id == req.Id, ct);

        if (session == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(session, req.IfMatch);

        var hasManagePermission = HttpContext.User.HasClaim("permissions", AppPermissions.AttendanceManage);
        var isSupervisor = session.Employee.Supervisors.Any(s => s.SupervisorId == currentUser.EmployeeId);

        if (!SessionAccess.ActorAllowed(hasManagePermission, isSupervisor))
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        dbContext.AttendanceSessions.Remove(session);
        await timesheetSync.RecalculateDailyTimesheetAsync(
            session.OrganizationId,
            session.EmployeeId,
            session.Date,
            ct);

        auditLogger.LogAction<AttendanceSession>(
            session.Id,
            AuditActionType.Custom,
            $"Manual punch deleted. CheckIn was {session.CheckIn}, CheckOut was {session.CheckOut}.");

        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await new ManualPunchDeletedEvent
        {
            OrganizationId = session.OrganizationId,
            BranchId = session.BranchId,
            EmployeeId = session.EmployeeId,
            Date = session.Date
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        await Send.NoContentAsync(ct);
    }
}

public sealed class DeleteSessionMapper : Mapper<DeleteSessionRequest, object, AttendanceSession> { }