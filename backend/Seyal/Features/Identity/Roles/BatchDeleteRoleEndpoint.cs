using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Identity.Roles;

[BatchLimits(500)]
public class BatchDeleteRoleRequest
{
    public List<BatchDeleteRoleItem> Items { get; set; } = [];
}

public class BatchDeleteRoleItem
{
    public Guid Id { get; set; }
    public string IfMatch { get; set; } = string.Empty;
}

public class BatchDeleteRoleValidator : Validator<BatchDeleteRoleRequest>
{
    public BatchDeleteRoleValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchDeleteRoleItemValidator : Validator<BatchDeleteRoleItem>
{
    public BatchDeleteRoleItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("Id is required.");
        RuleFor(x => x.IfMatch).NotEmpty().WithMessage("If-Match is required.");
    }
}

public class BatchDeleteRoleEndpoint(AppDbContext dbContext)
    : Endpoint<BatchDeleteRoleRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("roles/batch/delete");
        Group<IdentityGroup>();
        Definition.RequirePermission(AppPermissions.RolesManage, true);
    }

    public override async Task HandleAsync(BatchDeleteRoleRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var itemValidator = new BatchDeleteRoleItemValidator();
        var ids = req.Items.Select(i => i.Id).ToList();

        var roles = await dbContext.Roles
                                   .Include(r => r.UserRoles)
                                   .Include(r => r.InvitationRoles.Where(i
                                       => i.Invitation.Status == InvitationStatus.Pending))
                                   .Where(r => ids.Contains(r.Id))
                                   .ToListAsync(ct);

        var systemRoles = new List<string> { AppRoles.Admin, AppRoles.HrManager, AppRoles.Employee };

        for (var i = 0; i < req.Items.Count; i++)
        {
            await using var itemSavepoint = await BatchItemSavepoint.BeginAsync(dbContext, response, i, ct);
            var reqItem = req.Items[i];

            // Structural Validation
            var valResult = await itemValidator.ValidateAsync(reqItem, ct);

            if (!valResult.IsValid)
            {
                var errors = valResult.Errors
                                      .GroupBy(e => e.PropertyName)
                                      .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());

                response.Failed.Add(new() { Index = i, Status = 400, Errors = errors });

                continue;
            }

            // Lookups
            var role = roles.FirstOrDefault(r => r.Id == reqItem.Id);

            if (role == null)
            {
                response.Failed.Add(new() { Index = i, Status = 404, Errors = new() { ["Id"] = ["Not found."] } });

                continue;
            }

            if (!ConcurrencyTokenHelper.TryParseHeader(reqItem.IfMatch, out var xmin))
            {
                response.Failed.Add(
                    new() { Index = i, Status = 400, Errors = new() { ["IfMatch"] = ["Invalid token format."] } });

                continue;
            }
            dbContext.Entry(role).Property(r => r.xmin).OriginalValue = xmin;

            // Business Rules
            if (systemRoles.Contains(role.Name))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new() { ["Name"] = ["System roles cannot be deleted."] }
                    });

                continue;
            }

            if (role.UserRoles.Count != 0)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new() { ["AssignedUsers"] = ["Cannot delete role with active users assigned."] }
                    });

                continue;
            }

            if (role.InvitationRoles.Count != 0)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new()
                            { ["PendingInvitations"] = ["Cannot delete role with pending invitations targeting it."] }
                    });

                continue;
            }

            dbContext.Roles.Remove(role);
            response.Successful.Add(new() { Index = i, Id = reqItem.Id, Status = 204 });
            await itemSavepoint.SaveAsync(ct);
        }

        await transaction.CommitAsync(ct);

        await Send.ResponseAsync(response, 207, ct);
    }
}