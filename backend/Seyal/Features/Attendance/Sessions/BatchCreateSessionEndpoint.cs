using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Services;
using Seyal.Features.Attendance.Sessions.Services;
using Seyal.Features.Common;
using Seyal.Features.Common.Services;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Sessions;

[BatchLimits(1000)]
public class BatchCreateSessionRequest
{
    public List<BatchCreateSessionItem> Sessions { get; set; } = [];
}

public class BatchCreateSessionItem
{
    public Guid EmployeeId { get; set; }
    public DateOnly Date { get; set; }
    public DateTime CheckIn { get; set; }
    public DateTime? CheckOut { get; set; }
}

public class BatchCreateSessionValidator : Validator<BatchCreateSessionRequest>
{
    public BatchCreateSessionValidator()
    {
        RuleFor(x => x.Sessions)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchCreateSessionItemValidator : Validator<BatchCreateSessionItem>
{
    public BatchCreateSessionItemValidator()
    {
        RuleFor(x => x.CheckOut)
            .GreaterThan(x => x.CheckIn).When(x => x.CheckOut.HasValue)
            .WithMessage("CheckOut time must be after CheckIn time.");
    }
}

public class BatchCreateSessionEndpoint(AppDbContext dbContext,
                                        ITimezoneService tzService,
                                        ICurrentUserService currentUser,
                                        ITimesheetEvaluationService timesheetEvaluationService)
    : Endpoint<BatchCreateSessionRequest, BatchOperationResponse, BatchCreateSessionMapper>
{
    public override void Configure()
    {
        Post("attendance/sessions/batch");
        Group<AttendanceGroup>();
        ClaimsAll("organization_id");
    }

    public override async Task HandleAsync(BatchCreateSessionRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var notifications = new List<Func<Task>>();
        var response = new BatchOperationResponse { TotalProcessed = req.Sessions.Count };
        var validator = new BatchCreateSessionItemValidator();
        var hasManagePermission = HttpContext.User.HasClaim("permissions", AppPermissions.AttendanceManage);

        for (var i = 0; i < req.Sessions.Count; i++)
        {
            var item = req.Sessions[i];
            var validation = await validator.ValidateAsync(item, ct);

            if (!validation.IsValid)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 400,
                        Errors = validation.Errors.GroupBy(e => e.PropertyName)
                                           .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray())
                    });

                continue;
            }
            var session = await AttendanceSessionBatchMutation.ExecuteAsync(
                              dbContext,
                              timesheetEvaluationService,
                              response,
                              i,
                              201,
                              async db =>
                              {
                                  var organizationId = currentUser.OrganizationId!.Value;
                                  await new EmployeeAssignmentService(db, db.Clock).LockAsync(
                                      organizationId,
                                      item.EmployeeId,
                                      ct);
                                  var employee =
                                      await db.Employees.FirstOrDefaultAsync(e => e.Id == item.EmployeeId, ct) ??
                                      throw new ApiException(404, "Employee not found.");
                                  var assignment = await new EmployeeAssignmentService(db, db.Clock)
                                                       .ResolveAsync(organizationId, item.EmployeeId, item.Date, ct) ??
                                                   throw new ApiException(
                                                       409,
                                                       "Employee has no assignment on this date.");

                                  if (!currentUser.CanAccessBranch(
                                          assignment.BranchId,
                                          AppPermissions.AttendanceManage) &&
                                      item.EmployeeId != currentUser.EmployeeId)
                                  {
                                      throw new ApiException(
                                          403,
                                          "Employee has no accessible assignment on this date.");
                                  }

                                  if (!hasManagePermission &&
                                      !employee.Supervisors.Any(s => s.SupervisorId == currentUser.EmployeeId))
                                      throw new ApiException(403, "Forbidden.");

                                  var entity = Map.ToEntity(item, organizationId);
                                  entity.Timezone = (await tzService.GetEffectiveTimezoneAsync(
                                                         organizationId,
                                                         assignment.BranchId,
                                                         ct)).Id;
                                  db.AttendanceSessions.Add(entity);

                                  return entity;
                              },
                              ct);

            if (session != null)
            {
                notifications.Add(() => new ManualPunchCreatedEvent
                {
                    OrganizationId = session.OrganizationId, BranchId = session.BranchId,
                    EmployeeId = session.EmployeeId, Date = session.Date,
                    SessionId = session.Id, CheckIn = session.CheckIn, CheckOut = session.CheckOut
                }.PublishAsync(Mode.WaitForNone, CancellationToken.None));
            }
        }
        await transaction.CommitAsync(ct);
        foreach (var publish in notifications)
            await publish();
        await Send.ResponseAsync(response, 207, ct);
    }
}

public sealed class
    BatchCreateSessionMapper : Mapper<BatchCreateSessionRequest, BatchOperationResponse, AttendanceSession>
{
    public AttendanceSession ToEntity(BatchCreateSessionItem item, Guid organizationId)
    {
        var checkInUtc = DateTime.SpecifyKind(item.CheckIn, DateTimeKind.Utc);
        var checkOutUtc = item.CheckOut.HasValue
                              ? DateTime.SpecifyKind(item.CheckOut.Value, DateTimeKind.Utc)
                              : (DateTime?)null;

        return new()
        {
            OrganizationId = organizationId,
            EmployeeId = item.EmployeeId,
            Date = item.Date,
            CheckIn = checkInUtc,
            CheckOut = checkOutUtc,
            TotalMinutes = checkOutUtc.HasValue ? (int)(checkOutUtc.Value - checkInUtc).TotalMinutes : null
        };
    }
}