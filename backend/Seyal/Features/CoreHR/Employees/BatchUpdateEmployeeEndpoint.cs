using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Employees;

[BatchLimits(500)]
public class BatchUpdateEmployeeRequest
{
    public List<UpdateEmployeeItem> Updates { get; set; } = [];
}

public class UpdateEmployeeItem
{
    public Guid Id { get; set; }
    public string IfMatch { get; set; } = string.Empty;
    public string? EmployeeCode { get; set; }
    public string? FirstName { get; set; }
    public string? LastName { get; set; }

    public int NumberOfChildren { get; set; }
    public bool IsSpeciallyAbled { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public DateOnly JoinedAt { get; set; }

    public EmployeeStatus Status { get; set; }
}

public class BatchUpdateEmployeeValidator : Validator<BatchUpdateEmployeeRequest>
{
    public BatchUpdateEmployeeValidator()
    {
        RuleFor(x => x.Updates)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class UpdateEmployeeItemValidator : Validator<UpdateEmployeeItem>
{
    public UpdateEmployeeItemValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match header is required.");
        RuleFor(x => x.Status).IsInEnum().WithMessage("Invalid status selected.");

        RuleFor(x => x.EmployeeCode)
            .MaximumLength(64).WithMessage("EmployeeCode cannot exceed 64 characters.");

        RuleFor(x => x.FirstName)
            .Must(name => !string.IsNullOrWhiteSpace(name)).WithMessage("First name cannot be blank.")
            .MaximumLength(256)
            .When(x => x.FirstName != null);

        RuleFor(x => x.LastName)
            .MaximumLength(256);

        RuleFor(x => x.NumberOfChildren)
            .GreaterThanOrEqualTo(0).WithMessage("Cannot be negative.");

        RuleFor(x => x.DateOfBirth)
            .Must(d => !d.HasValue || d.Value != default)
            .WithMessage("Date of birth cannot be 0001-01-01.")
            .Must(d => !d.HasValue || d.Value <= DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime))
            .WithMessage("Cannot be in the future.");

        RuleFor(x => x.JoinedAt)
            .NotEmpty().WithMessage("Joined date is required.");
    }
}

public class BatchUpdateEmployeeEndpoint(AppDbContext dbContext,
                                         ICurrentUserService currentUser,
                                         TimeProvider timeProvider,
                                         IEmployeeCodeGeneratorService codeGenerator)
    : Endpoint<BatchUpdateEmployeeRequest, BatchOperationResponse, BatchUpdateEmployeeMapper>
{
    public override void Configure()
    {
        Patch("employees/batch");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(BatchUpdateEmployeeRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        await HierarchyIntegrity.LoadAsync(dbContext, true, ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Updates.Count };
        var itemValidator = new UpdateEmployeeItemValidator(timeProvider);

        var ids = req.Updates.Select(u => u.Id).ToList();
        var employees = await dbContext.Employees.Include(e => e.Assignments)
                                       .Include(e => e.User)
                                       .AuthorizeScope(
                                           currentUser,
                                           AppPermissions.EmployeesManage).Where(e => ids.Contains(e.Id))
                                       .ToListAsync(ct);
        var organizationId = currentUser.OrganizationId!.Value;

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

            var employee = employees.FirstOrDefault(e => e.Id == update.Id);

            if (employee == null)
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
                        Errors = new() { ["IfMatch"] = ["Invalid format."] }
                    });

                continue;
            }

            if (employee.xmin != xmin)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 412,
                        Errors = new()
                            { ["IfMatch"] = ["Precondition Failed: The entity has been modified by another user."] }
                    });

                continue;
            }
            if (dbContext.Entry(employee).State == EntityState.Detached)
                dbContext.Attach(employee);

            var requestedCode = string.IsNullOrWhiteSpace(update.EmployeeCode) ? null : update.EmployeeCode.Trim();

            if (employee.Status == EmployeeStatus.Separated && update.Status != EmployeeStatus.Separated)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new() { ["Status"] = ["Cannot reactivate separated employee here."] }
                    });

                continue;
            }

            if (employee.Status != EmployeeStatus.Separated && update.Status == EmployeeStatus.Separated)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new() { ["Status"] = ["Cannot separate employee here."] }
                    });

                continue;
            }

            if (requestedCode != null &&
                !string.Equals(employee.EmployeeCode, requestedCode, StringComparison.Ordinal))
            {
                if (await EmployeeCodeAvailability.IsInUseAsync(dbContext, employee.Id, requestedCode, ct))
                {
                    response.Failed.Add(
                        new()
                        {
                            Index = i, Status = 409,
                            Errors = new() { ["EmployeeCode"] = ["Already in use."] }
                        });

                    continue;
                }

                employee.EmployeeCode = requestedCode;
            }
            else if (employee.EmployeeCode == null && employee.BranchId.HasValue)
            {
                employee.EmployeeCode = await codeGenerator.GenerateNextCodeAsync(
                                            organizationId,
                                            employee.BranchId.Value,
                                            update.JoinedAt,
                                            ct);
            }

            if (update.JoinedAt != employee.JoinedAt &&
                !await EmployeeJoinDateCorrection.TryApplyAsync(dbContext, employee, update.JoinedAt, ct))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i,
                        Status = 409,
                        Errors = new()
                        {
                            ["JoinedAt"] =
                            [
                                "Joined date cannot be changed because the initial assignment or recorded history conflicts."
                            ]
                        }
                    });

                continue;
            }

            Map.UpdateEntity(update, employee);

            var employeeEntry = dbContext.Entry(employee);
            employeeEntry.Property(e => e.xmin).OriginalValue = xmin;

            // A name-only change must still participate in employee concurrency.
            var userEntry = dbContext.Entry(employee.User);
            if (userEntry.Property(u => u.FirstName).IsModified || userEntry.Property(u => u.LastName).IsModified)
                employeeEntry.Property(e => e.UpdatedAt).IsModified = true;

            if (!await itemSavepoint.SaveAsync(ct))
                continue;

            response.Successful.Add(
                new()
                {
                    Index = i, Id = employee.Id, Status = 200,
                    ConcurrencyToken = employee.xmin.ToString()
                });
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}

public sealed class BatchUpdateEmployeeMapper : Mapper<BatchUpdateEmployeeRequest, BatchOperationResponse, Employee>
{
    public void UpdateEntity(UpdateEmployeeItem update, Employee employee)
    {
        if (update.FirstName != null)
            employee.User.FirstName = update.FirstName.Trim();
        if (update.LastName != null)
            employee.User.LastName = update.LastName.Trim();

        employee.NumberOfChildren = update.NumberOfChildren;
        employee.IsSpeciallyAbled = update.IsSpeciallyAbled;
        employee.DateOfBirth = update.DateOfBirth;
        employee.JoinedAt = update.JoinedAt;

        employee.Status = update.Status;
    }
}