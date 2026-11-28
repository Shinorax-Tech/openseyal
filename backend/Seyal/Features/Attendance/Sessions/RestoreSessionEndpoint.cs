using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Common.Services;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Sessions;

public class RestoreSessionRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class RestoreSessionEndpoint(AppDbContext dbContext,
                                    ICurrentUserService currentUser,
                                    IAuditLoggerService auditLogger,
                                    IAttendanceTimesheetSyncService timesheetSync,
                                    IEmployeeAssignmentService employeeAssignmentService)
    : Endpoint<RestoreSessionRequest, SessionResponse, RestoreSessionMapper>
{
    public override void Configure()
    {
        Post("attendance/sessions/{id}/restore");
        Group<AttendanceGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(RestoreSessionRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var ownerId = await dbContext.AttendanceSessions
                                     .IgnoreQueryFilters(["SoftDelete"])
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
                                     .IgnoreQueryFilters(["SoftDelete"])
                                     .Include(s => s.Employee).ThenInclude(e => e.Shift)
                                     .Include(s => s.Employee).ThenInclude(e => e.User)
                                     .Include(s => s.Employee).ThenInclude(e => e.Department)
                                     .Include(s => s.Employee).ThenInclude(e => e.Branch)
                                     .ThenInclude(b => b!.WorkWeekProfile)
                                     .Include(s => s.Employee).ThenInclude(e => e.WorkWeekProfile)
                                     .FirstOrDefaultAsync(s => s.Id == req.Id && s.DeletedAt != null, ct);

        if (session == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var hasManagePermission = HttpContext.User.HasClaim("permissions", AppPermissions.AttendanceManage);
        var isSupervisor = session.Employee.Supervisors.Any(s => s.SupervisorId == currentUser.EmployeeId);

        if (!SessionAccess.ActorAllowed(hasManagePermission, isSupervisor))
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        session.DeletedAt = null;

        var hasOverlap = await SessionAccess.OverlappingIds(dbContext).AnyAsync(id => id == session.Id, ct);

        if (hasOverlap)
            throw new ApiException(409, "The restored punch session overlaps with an existing session.");

        await timesheetSync.RecalculateDailyTimesheetAsync(
            session.OrganizationId,
            session.EmployeeId,
            session.Date,
            ct);

        auditLogger.LogAction<AttendanceSession>(
            session.Id,
            AuditActionType.Custom,
            $"Manual punch restored. CheckIn was {session.CheckIn}, CheckOut was {session.CheckOut}.");

        dbContext.RequireVersion(session, req.IfMatch);

        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await new ManualPunchCreatedEvent
        {
            OrganizationId = session.OrganizationId,
            BranchId = session.BranchId,
            EmployeeId = session.EmployeeId,
            SessionId = session.Id,
            Date = session.Date,
            CheckIn = session.CheckIn,
            CheckOut = session.CheckOut
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        var response = Map.FromEntity(session);
        await SessionAccess.PopulateAsync(dbContext, currentUser, HttpContext.User, [response], ct);
        await Send.OkAsync(response, ct);
    }
}

public sealed class RestoreSessionMapper : Mapper<RestoreSessionRequest, SessionResponse, AttendanceSession>
{
    public override SessionResponse FromEntity(AttendanceSession e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            EmployeeId = e.EmployeeId,
            EmployeeCode = e.Employee.EmployeeCode,
            EmployeeName = e.Employee.User is { } user ? user.FirstName + " " + user.LastName : string.Empty,
            BranchId = e.BranchId,
            BranchName = e.BranchName,
            DepartmentId = e.DepartmentId,
            DepartmentName = e.DepartmentName,
            Date = e.Date,
            CheckIn = e.CheckIn,
            CheckOut = e.CheckOut,
            TotalMinutes = e.TotalMinutes,
            ConcurrencyToken = e.xmin.ToString()
        };
}