using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.FbpDeclarations;

[BatchLimits(500)]
public class BatchApproveFbpDeclarationRequest
{
    public List<BatchApproveFbpDeclarationItem> Items { get; set; } = [];
}

public class BatchApproveFbpDeclarationItem
{
    public Guid Id { get; set; }
    public string IfMatch { get; set; } = string.Empty;
    public List<FbpAllocationOverrideDto> Allocations { get; set; } = [];
}

public class BatchApproveFbpDeclarationValidator : Validator<BatchApproveFbpDeclarationRequest>
{
    public BatchApproveFbpDeclarationValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchApproveFbpDeclarationItemValidator : Validator<BatchApproveFbpDeclarationItem>
{
    public BatchApproveFbpDeclarationItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.IfMatch).NotEmpty();
    }
}

public class BatchApproveFbpDeclarationEndpoint(AppDbContext dbContext,
                                                ICurrentUserService currentUser,
                                                FbpPoolCalculator pool)
    : Endpoint<BatchApproveFbpDeclarationRequest, BatchOperationResponse>
{
    public override void Configure()
    {
        Post("batch/approve");
        Group<FbpDeclarationGroup>();
        Definition.RequirePermission(AppPermissions.PayrollApprove);
    }

    public override async Task HandleAsync(BatchApproveFbpDeclarationRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var notifications = new List<Func<Task>>();
        var itemValidator = new BatchApproveFbpDeclarationItemValidator();
        var organizationId = currentUser.OrganizationId!.Value;

        var ids = req.Items.Select(item => item.Id).Distinct().ToList();
        var declarations = await dbContext.EmployeeFbpDeclarations.AuthorizeScope(
                                              currentUser,
                                              AppPermissions.PayrollApprove)
                                          .Where(f => f.OrganizationId == organizationId && ids.Contains(f.Id))
                                          .ToListAsync(ct);

        var empIds = declarations.Select(d => d.EmployeeId).Distinct().ToArray();
        var fiscalPeriods = declarations.Select(d => d.FiscalPeriod).Distinct().ToList();
        var startDates = fiscalPeriods.Select(f => f.StartDate).ToList();
        var endDates = fiscalPeriods.Select(f => f.EndDate).ToList();
        var existingBalances = await dbContext.ReimbursementBalances
                                              .Where(b => b.OrganizationId == organizationId &&
                                                          empIds.Contains(b.EmployeeId) &&
                                                          startDates.Contains(b.FiscalPeriod.StartDate) &&
                                                          endDates.Contains(b.FiscalPeriod.EndDate))
                                              .ToListAsync(ct);

        var salaries = declarations.Count == 0
                           ? []
                           : await pool.LoadSalariesAsync(organizationId, empIds, startDates.Min(), endDates.Max(), ct);
        var salariesByEmployee = salaries.ToLookup(s => s.EmployeeId);

        for (var i = 0; i < req.Items.Count; i++)
        {
            await using var itemSavepoint = await BatchItemSavepoint.BeginAsync(dbContext, response, i, ct);
            var update = req.Items[i];
            var activeEntities = new List<EmployeeFbpDeclaration>();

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
                !currentUser.GetScope(AppPermissions.PayrollApprove).IsGlobal)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 403,
                        Errors = new() { ["EmployeeId"] = ["You cannot approve your own FBP declaration."] }
                    });

                continue;
            }

            if (declaration.Status != FbpDeclarationStatus.Submitted)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new()
                            { ["Status"] = [$"Cannot approve declaration currently in {declaration.Status} status."] }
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

            decimal payrollLimit;

            try
            {
                payrollLimit = pool.Calculate(declaration.FiscalPeriod, salariesByEmployee[declaration.EmployeeId]);
            }
            catch (ApiException ex)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = ex.StatusCode,
                        Errors = new() { [ex.PropertyName ?? "TotalFbpPool"] = [ex.Message] }
                    });

                continue;
            }

            if (!FbpApprovalAmounts.TryResolve(
                    declaration,
                    update.Allocations,
                    payrollLimit,
                    out var allocations,
                    out var error))
            {
                response.Failed.Add(new() { Index = i, Status = 400, Errors = new() { ["Allocations"] = [error] } });

                continue;
            }

            var balancesBeforeItem = existingBalances.ToArray();
            FbpApprovalAmounts.Apply(declaration, allocations);
            dbContext.Entry(declaration).Property(f => f.xmin).OriginalValue = xmin;

            foreach (var alloc in declaration.Allocations)
            {
                var existingBalance = existingBalances
                    .FirstOrDefault(b => b.EmployeeId == declaration.EmployeeId &&
                                         b.ReimbursementComponentId == alloc.ReimbursementComponentId &&
                                         b.FiscalPeriod.StartDate == declaration.FiscalPeriod.StartDate &&
                                         b.FiscalPeriod.EndDate == declaration.FiscalPeriod.EndDate);

                if (existingBalance == null)
                {
                    var newBalance = new ReimbursementBalance
                    {
                        OrganizationId = organizationId,
                        EmployeeId = declaration.EmployeeId,
                        ReimbursementComponentId = alloc.ReimbursementComponentId,
                        FiscalPeriod = declaration.FiscalPeriod,
                        TotalAllotted = alloc.ApprovedAmount,
                        ClaimedSoFar = 0
                    };
                    dbContext.ReimbursementBalances.Add(newBalance);
                    existingBalances.Add(newBalance);
                }
                else
                    existingBalance.TotalAllotted = alloc.ApprovedAmount;
            }

            activeEntities.Add(declaration);

            if (!await itemSavepoint.SaveAsync(ct))
            {
                existingBalances.Clear();
                existingBalances.AddRange(balancesBeforeItem);

                continue;
            }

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
                    notifications.Add(() => new FbpDeclarationApprovedEvent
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