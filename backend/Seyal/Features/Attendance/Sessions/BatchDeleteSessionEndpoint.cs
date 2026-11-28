using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Services;
using Seyal.Features.Attendance.Sessions.Services;
using Seyal.Features.Common;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Sessions;

[BatchLimits(500)]
public class BatchDeleteSessionRequest
{
    public List<BatchDeleteSessionItem> Items { get; set; } = [];
}

public class BatchDeleteSessionItem
{
    public Guid Id { get; set; }
    public string IfMatch { get; set; } = string.Empty;
}

public class BatchDeleteSessionValidator : Validator<BatchDeleteSessionRequest>
{
    public BatchDeleteSessionValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchDeleteSessionItemValidator : Validator<BatchDeleteSessionItem>
{
    public BatchDeleteSessionItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match is required.");
    }
}

public class BatchDeleteSessionEndpoint(AppDbContext dbContext,
                                        ICurrentUserService currentUser,
                                        ITimesheetEvaluationService timesheetEvaluationService)
    : Endpoint<BatchDeleteSessionRequest, BatchOperationResponse, BatchDeleteSessionMapper>
{
    public override void Configure()
    {
        Post("attendance/sessions/batch/delete");
        Group<AttendanceGroup>();
        ClaimsAll("organization_id");
    }

    public override async Task HandleAsync(BatchDeleteSessionRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var notifications = new List<Func<Task>>();
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var validator = new BatchDeleteSessionItemValidator();
        var hasManagePermission = HttpContext.User.HasClaim("permissions", AppPermissions.AttendanceManage);

        for (var i = 0; i < req.Items.Count; i++)
        {
            var item = req.Items[i];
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
                              204,
                              async db =>
                              {
                                  var entity =
                                      await AttendanceSessionBatchMutation.FindForUpdateAsync(
                                          db,
                                          currentUser,
                                          item.Id,
                                          false,
                                          ct);

                                  if (!SessionAccess.ActorAllowed(
                                          hasManagePermission,
                                          entity.Employee.Supervisors.Any(s
                                              => s.SupervisorId == currentUser.EmployeeId)))
                                      throw new ApiException(403, "Forbidden.");

                                  AttendanceSessionBatchMutation.BindToken(db, entity, item.IfMatch);
                                  db.AttendanceSessions.Remove(entity);

                                  return entity;
                              },
                              ct);

            if (session != null)
            {
                notifications.Add(() => new ManualPunchDeletedEvent
                {
                    OrganizationId = session.OrganizationId, BranchId = session.BranchId,
                    EmployeeId = session.EmployeeId, Date = session.Date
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
    BatchDeleteSessionMapper : Mapper<BatchDeleteSessionRequest, BatchOperationResponse, AttendanceSession> { }