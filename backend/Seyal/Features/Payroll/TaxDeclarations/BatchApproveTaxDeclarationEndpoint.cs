using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.TaxDeclarations;

[BatchLimits(500)]
public class BatchApproveTaxDeclarationRequest
{
    public List<BatchApproveTaxDeclarationItem> Items { get; set; } = [];
}

public class BatchApproveTaxDeclarationItem
{
    public Guid Id { get; set; }
    public string IfMatch { get; set; } = string.Empty;
    public List<ApproveTaxDeclarationItemOverride> Items { get; set; } = [];
}

public class BatchApproveTaxDeclarationValidator : Validator<BatchApproveTaxDeclarationRequest>
{
    public BatchApproveTaxDeclarationValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchApproveTaxDeclarationItemValidator : Validator<BatchApproveTaxDeclarationItem>
{
    public BatchApproveTaxDeclarationItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.IfMatch).NotEmpty();
    }
}

public class BatchApproveTaxDeclarationEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<BatchApproveTaxDeclarationRequest, BatchOperationResponse, BatchApproveTaxDeclarationMapper>
{
    public override void Configure()
    {
        Post("batch/approve");
        Group<TaxDeclarationGroup>();
        Definition.RequirePermission(AppPermissions.TaxDeclarationsApprove);
    }

    public override async Task HandleAsync(BatchApproveTaxDeclarationRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var notifications = new List<Func<Task>>();
        var itemValidator = new BatchApproveTaxDeclarationItemValidator();
        var organizationId = currentUser.OrganizationId!.Value;
        var currentEmployeeId = currentUser.EmployeeId!.Value;

        var ids = req.Items.Select(item => item.Id).Distinct().ToList();
        var declarations = await dbContext.InvestmentDeclarations.AuthorizeScope(
                                              currentUser,
                                              AppPermissions.TaxDeclarationsApprove)
                                          .Include(d => d.Items)
                                          .Where(d => d.OrganizationId == organizationId && ids.Contains(d.Id))
                                          .ToListAsync(ct);

        for (var i = 0; i < req.Items.Count; i++)
        {
            await using var itemSavepoint = await BatchItemSavepoint.BeginAsync(dbContext, response, i, ct);
            var update = req.Items[i];
            var activeEntities = new List<InvestmentDeclaration>();

            var valResult = await itemValidator.ValidateAsync(update, ct);

            if (!valResult.IsValid)
            {
                var errors = valResult.Errors.GroupBy(e => e.PropertyName)
                                      .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                response.Failed.Add(new() { Index = i, Status = 400, Errors = errors });

                continue;
            }

            var declaration = declarations.FirstOrDefault(d => d.Id == update.Id);

            if (declaration == null)
            {
                response.Failed.Add(new() { Index = i, Status = 404, Errors = new() { ["Id"] = ["Not found."] } });

                continue;
            }

            if (declaration.EmployeeId == currentUser.EmployeeId &&
                !currentUser.GetScope(AppPermissions.TaxDeclarationsApprove).IsGlobal)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 403,
                        Errors = new() { ["EmployeeId"] = ["You cannot approve your own tax declaration."] }
                    });

                continue;
            }

            if (declaration.Status != InvestmentDeclarationStatus.Submitted)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new()
                            { ["Status"] = [$"Cannot approve a POI currently in {declaration.Status} status."] }
                    });

                continue;
            }

            if (!ConcurrencyTokenHelper.TryParseHeader(update.IfMatch, out var xmin))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 400,
                        Errors = new() { ["IfMatch"] = ["Invalid If-Match token format."] }
                    });

                continue;
            }

            Map.UpdateEntity(update, declaration, currentEmployeeId);
            dbContext.Entry(declaration).Property(d => d.xmin).OriginalValue = xmin;

            activeEntities.Add(declaration);

            if (!await itemSavepoint.SaveAsync(ct))
                continue;

            response.Successful.Add(
                new()
                {
                    Index = i, Id = declaration.Id, Status = 200,
                    ConcurrencyToken = declaration.xmin.ToString()
                });

            foreach (var completed in activeEntities)
            {
                if (response.Successful.Any(s => s.Id == completed.Id))
                {
                    notifications.Add(() => new TaxDeclarationApprovedEvent
                    {
                        OrganizationId = completed.OrganizationId,
                        BranchId = completed.BranchId,
                        EmployeeId = completed.EmployeeId,
                        DeclarationId = completed.Id,
                        FiscalYear = $"{completed.FiscalPeriod.StartDate.Year}-{completed.FiscalPeriod.EndDate.Year}"
                    }.PublishAsync(Mode.WaitForNone, CancellationToken.None));
                }
            }
        }

        await transaction.CommitAsync(ct);
        foreach (var publish in notifications)
            await publish();

        await Send.ResponseAsync(response, 207, ct);
    }
}

public sealed class
    BatchApproveTaxDeclarationMapper : Mapper<BatchApproveTaxDeclarationRequest, BatchOperationResponse,
    InvestmentDeclaration>
{
    public void UpdateEntity(BatchApproveTaxDeclarationItem update,
                             InvestmentDeclaration declaration,
                             Guid currentEmployeeId)
    {
        var overrideDict = update.Items.ToDictionary(item => item.ItemId, item => item.ApprovedAmount);

        foreach (var item in declaration.Items)
        {
            item.ApprovedAmount = overrideDict.TryGetValue(item.Id, out var manualOverride)
                                      ? Math.Min(manualOverride, item.DeclaredAmount)
                                      : item.DeclaredAmount; // Default to full approval
        }

        declaration.Status = InvestmentDeclarationStatus.Reviewed;
        declaration.ReviewedById = currentEmployeeId;
    }
}