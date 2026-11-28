using System.Globalization;
using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Common.Services;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Attendance.Timesheets;

[BatchLimits(500)]
public class BatchUpdateTimeSheetRequest
{
    public List<BatchUpdateTimeSheetItem> Updates { get; set; } = [];
}

public class BatchUpdateTimeSheetItem
{
    public Guid Id { get; set; }
    public string IfMatch { get; set; } = string.Empty;
    public AttendanceStatus Status { get; set; }
    public decimal? HoursObserved { get; set; }
}

public class BatchUpdateTimeSheetValidator : Validator<BatchUpdateTimeSheetRequest>
{
    public BatchUpdateTimeSheetValidator()
    {
        RuleFor(x => x.Updates)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchUpdateTimeSheetItemValidator : Validator<BatchUpdateTimeSheetItem>
{
    public BatchUpdateTimeSheetItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match header is required.");
        RuleFor(x => x.Status).IsInEnum().WithMessage("Invalid attendance status.");
        RuleFor(x => x.HoursObserved)
            .GreaterThanOrEqualTo(0).When(x => x.HoursObserved.HasValue)
            .WithMessage("Observed hours cannot be negative.")
            .LessThanOrEqualTo(24).When(x => x.HoursObserved.HasValue)
            .WithMessage("Observed hours cannot exceed 24 in a single day.");
    }
}

public class BatchUpdateTimeSheetEndpoint(AppDbContext dbContext,
                                          ICurrentUserService currentUser,
                                          IAuditLoggerService auditLogger)
    : Endpoint<BatchUpdateTimeSheetRequest, BatchOperationResponse, BatchUpdateTimeSheetMapper>
{
    public override void Configure()
    {
        Patch("attendance/timesheets/batch");
        Group<AttendanceGroup>();
        ClaimsAll("organization_id");
    }

    public override async Task HandleAsync(BatchUpdateTimeSheetRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Updates.Count };
        var itemValidator = new BatchUpdateTimeSheetItemValidator();
        var ids = req.Updates.Select(u => u.Id).ToList();

        var timesheets = await dbContext.TimeSheets.Editable(currentUser)
                                        .Include(t => t.Employee)
                                        .Where(t => ids.Contains(t.Id))
                                        .ToListAsync(ct);

        var activeEntities = new List<TimeSheet>();

        for (var i = 0; i < req.Updates.Count; i++)
        {
            await using var itemSavepoint = await BatchItemSavepoint.BeginAsync(dbContext, response, i, ct);
            var update = req.Updates[i];

            var valResult = await itemValidator.ValidateAsync(update, ct);

            if (!valResult.IsValid)
            {
                var errors = valResult.Errors.GroupBy(e => e.PropertyName)
                                      .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                response.Failed.Add(new() { Index = i, Status = 400, Errors = errors });

                continue;
            }

            var timeSheet = timesheets.FirstOrDefault(t => t.Id == update.Id);

            if (timeSheet == null)
            {
                response.Failed.Add(new() { Index = i, Status = 404, Errors = new() { ["Id"] = ["Not found."] } });

                continue;
            }

            if (!ConcurrencyTokenHelper.TryParseHeader(update.IfMatch, out var xmin))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 400,
                        Errors = new() { ["IfMatch"] = ["Invalid ConcurrencyToken format."] }
                    });

                continue;
            }

            var oldStatus = timeSheet.Status;
            var oldHours = timeSheet.HoursObserved;

            Map.UpdateEntity(update, timeSheet);

            auditLogger.LogAction<TimeSheet>(
                timeSheet.Id,
                AuditActionType.Custom,
                $"Batch Timesheet Override: Status changed from {oldStatus} to {update.Status}. Observed Hours changed from {oldHours?.ToString(CultureInfo.InvariantCulture) ?? "None"} to {update.HoursObserved?.ToString(CultureInfo.InvariantCulture) ?? "None"}.");

            dbContext.Entry(timeSheet).Property(t => t.xmin).OriginalValue = xmin;

            activeEntities.Add(timeSheet);

            if (!await itemSavepoint.SaveAsync(ct))
                activeEntities.Remove(timeSheet);
            else
            {
                response.Successful.Add(
                    new()
                    {
                        Index = i, Id = timeSheet.Id, Status = 200,
                        ConcurrencyToken = timeSheet.xmin.ToString()
                    });
            }
        }

        await transaction.CommitAsync(ct);

        foreach (var timeSheet in activeEntities)
        {
            if (response.Successful.Any(s => s.Id == timeSheet.Id))
            {
                await new TimesheetOverriddenEvent
                {
                    OrganizationId = timeSheet.OrganizationId,
                    BranchId = timeSheet.BranchId,
                    EmployeeId = timeSheet.EmployeeId,
                    Date = timeSheet.Date,
                    Status = timeSheet.Status,
                    HoursObserved = timeSheet.HoursObserved
                }.PublishAsync(Mode.WaitForNone, CancellationToken.None);
            }
        }

        await Send.ResponseAsync(response, 207, ct);
    }
}

public sealed class BatchUpdateTimeSheetMapper : Mapper<BatchUpdateTimeSheetRequest, BatchOperationResponse, TimeSheet>
{
    public void UpdateEntity(BatchUpdateTimeSheetItem update, TimeSheet timeSheet)
    {
        timeSheet.Status = update.Status;
        timeSheet.HoursObserved = update.HoursObserved;
    }
}