using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Employees;

[BatchLimits(500)]
public class BatchUpdateEmployeeRolesRequest
{
    public List<UpdateEmployeeRoleItem> Updates { get; set; } = [];
}

public class UpdateEmployeeRoleItem
{
    public Guid Id { get; set; }
    public string IfMatch { get; set; } = string.Empty;
    public List<RoleAssignmentInput> Assignments { get; set; } = [];
}

public class BatchUpdateEmployeeRolesValidator : Validator<BatchUpdateEmployeeRolesRequest>
{
    public BatchUpdateEmployeeRolesValidator()
    {
        RuleFor(x => x.Updates)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class UpdateEmployeeRoleItemValidator : Validator<UpdateEmployeeRoleItem>
{
    public UpdateEmployeeRoleItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Employee Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match header equivalent is required.");
        RuleFor(x => x.Assignments).NotNull().WithMessage("Assignments list cannot be null.");
    }
}

public class BatchUpdateEmployeeRolesEndpoint(RoleAssignmentService assignments, AppDbContext db)
    : Endpoint<BatchUpdateEmployeeRolesRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Patch("employees/roles/batch");
        Group<CoreHRGroup>();
        Definition.AnyPermission(AppPermissions.RolesManage, AppPermissions.RoleAssignmentsManage);
        ClaimsAll("seyal_user_id", "organization_id");
    }

    public override async Task HandleAsync(BatchUpdateEmployeeRolesRequest req, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        var result = new BatchOperationResponse { TotalProcessed = req.Updates.Count };
        var seen = new HashSet<Guid>();

        for (var i = 0; i < req.Updates.Count; i++)
        {
            await using var itemSavepoint = await BatchItemSavepoint.BeginAsync(db, result, i, ct);
            var item = req.Updates[i];

            try
            {
                if (item.Id == Guid.Empty || !seen.Add(item.Id))
                    throw new ApiException(400, "Employee IDs must be valid and unique.");

                var employee = await assignments.ReplaceAsync(item.Id, item.IfMatch, item.Assignments, ct, false);

                if (!await itemSavepoint.SaveAsync(ct))
                    continue;

                result.Successful.Add(
                    new()
                    {
                        Index = i, Id = item.Id, Status = 200,
                        ConcurrencyToken = employee.xmin.ToString()
                    });
            }
            catch (ApiException ex)
            {
                result.Failed.Add(
                    new() { Index = i, Status = ex.StatusCode, Errors = new() { ["Assignments"] = [ex.Message] } });
            }
            catch (DbUpdateConcurrencyException)
            {
                result.Failed.Add(
                    new() { Index = i, Status = 412, Errors = new() { ["IfMatch"] = ["Modified by another user."] } });
            }
        }
        await transaction.CommitAsync(ct);
        await Send.ResponseAsync(result, 207, ct);
    }
}

public sealed class
    BatchUpdateEmployeeRolesMapper : Mapper<BatchUpdateEmployeeRolesRequest, BatchOperationResponse, UserRole>
{
    public UserRole ToUserRole(Guid userId, Guid roleId, Guid organizationId)
        => new()
        {
            UserId = userId,
            RoleId = roleId,
            OrganizationId = organizationId
        };
}