using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Common;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.SalaryRevisions;

[BatchLimits(500)]
public class BatchApproveSalaryRevisionRequest
{
    public List<BatchApproveSalaryRevisionItem> Items { get; set; } = [];
}

public class BatchApproveSalaryRevisionItem
{
    public Guid Id { get; set; }
    public string IfMatch { get; set; } = string.Empty;
}

public class BatchApproveSalaryRevisionValidator : Validator<BatchApproveSalaryRevisionRequest>
{
    public BatchApproveSalaryRevisionValidator()
    {
        RuleFor(x => x.Items)
            .NotEmpty().WithMessage("Batch cannot be empty.")
            .MaxBatchSize();
    }
}

public class BatchApproveSalaryRevisionItemValidator : Validator<BatchApproveSalaryRevisionItem>
{
    public BatchApproveSalaryRevisionItemValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.IfMatch).NotEmpty();
    }
}

public class BatchApproveSalaryRevisionEndpoint(AppDbContext dbContext,
                                                ICurrentUserService currentUser,
                                                IEmployeeAssignmentService employeeAssignmentService)
    : Endpoint<BatchApproveSalaryRevisionRequest, BatchOperationResponse, BatchApproveSalaryRevisionMapper>
{
    public override void Configure()
    {
        Post("batch/approve");
        Group<SalaryRevisionGroup>();
        Definition.RequirePermission(AppPermissions.PayrollApprove);
    }

    public override async Task HandleAsync(BatchApproveSalaryRevisionRequest req, CancellationToken ct)
    {
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        var response = new BatchOperationResponse { TotalProcessed = req.Items.Count };
        var notifications = new List<Func<Task>>();
        var itemValidator = new BatchApproveSalaryRevisionItemValidator();
        var organizationId = currentUser.OrganizationId!.Value;

        var ids = req.Items.Select(item => item.Id).Distinct().ToList();
        var revisions = await dbContext.SalaryRevisions.AuthorizeScope(
                                           currentUser,
                                           AppPermissions.PayrollApprove)
                                       .Where(r => r.OrganizationId == organizationId && ids.Contains(r.Id))
                                       .ToListAsync(ct);

        var employeeIds = revisions.Select(r => r.EmployeeId).Distinct().ToList();
        var activeSalaries = await dbContext.Salaries
                                            .Where(s => s.OrganizationId == organizationId &&
                                                        employeeIds.Contains(s.EmployeeId) &&
                                                        s.EffectiveTo == null)
                                            .ToListAsync(ct);

        for (var i = 0; i < req.Items.Count; i++)
        {
            await using var itemSavepoint = await BatchItemSavepoint.BeginAsync(dbContext, response, i, ct);
            var update = req.Items[i];
            var activeEntities = new List<SalaryRevision>();

            var valResult = await itemValidator.ValidateAsync(update, ct);

            if (!valResult.IsValid)
            {
                var errors = valResult.Errors.GroupBy(e => e.PropertyName)
                                      .ToDictionary(g => g.Key, g => g.Select(e => e.ErrorMessage).ToArray());
                response.Failed.Add(new() { Index = i, Status = 400, Errors = errors });

                continue;
            }

            var revision = revisions.FirstOrDefault(r => r.Id == update.Id);

            if (revision == null)
            {
                response.Failed.Add(new() { Index = i, Status = 404, Errors = new() { ["Id"] = ["Not found."] } });

                continue;
            }

            if (revision.EmployeeId == currentUser.EmployeeId &&
                !currentUser.GetScope(AppPermissions.PayrollApprove).IsGlobal)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 403,
                        Errors = new() { ["EmployeeId"] = ["You cannot approve your own salary revision."] }
                    });

                continue;
            }

            if (revision.RevisionStatus != RevisionStatus.Pending)
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new()
                            { ["Status"] = [$"Cannot approve revision currently in {revision.RevisionStatus} status."] }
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

            if (revision.Components.Any(c
                    => !SalaryRevisionComponentRules.IsSupported(c.ComponentType, c.CalculationType)))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 409,
                        Errors = new() { ["Components"] = [SalaryRevisionComponentRules.SupportedComponentsMessage] }
                    });

                continue;
            }

            var activeSalary = activeSalaries.FirstOrDefault(s => s.EmployeeId == revision.EmployeeId);

            var assignment = await employeeAssignmentService
                                 .ResolveAsync(organizationId, revision.EmployeeId, revision.EffectiveFrom, ct);

            if (assignment == null || !currentUser.CanAccessBranch(assignment.BranchId, AppPermissions.PayrollApprove))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = assignment == null ? 409 : 403,
                        Errors = new()
                            { ["Assignment"] = ["Salary effective date requires an authorized branch assignment."] }
                    });

                continue;
            }

            if (activeSalary != null &&
                !currentUser.CanAccess(AppPermissions.PayrollApprove, activeSalary.BranchId, activeSalary.DepartmentId))
            {
                response.Failed.Add(
                    new()
                    {
                        Index = i, Status = 403,
                        Errors = new() { ["Salary"] = ["The active salary is outside your administrative scope."] }
                    });

                continue;
            }

            if (activeSalary != null)
            {
                if (revision.EffectiveFrom <= activeSalary.EffectiveFrom)
                {
                    response.Failed.Add(
                        new()
                        {
                            Index = i, Status = 409,
                            Errors = new()
                            {
                                ["EffectiveFrom"] =
                                [
                                    "A newer or conflicting active salary exists that starts after this revision's effective date."
                                ]
                            }
                        });

                    continue;
                }

                // Close the old salary timeline
                activeSalary.EffectiveTo = revision.EffectiveFrom.AddDays(-1);

                revision.PreviousCtc = activeSalary.AnnualCtc;

                if (revision.PreviousCtc > 0)
                {
                    var change = (revision.RevisedCtc - revision.PreviousCtc) / revision.PreviousCtc * 100m;
                    revision.ChangeInPercentage = Math.Round(change, 2);
                }
            }

            var newSalary = Map.ToSalary(revision, organizationId, activeSalary?.Id);

            dbContext.Salaries.Add(newSalary);

            revision.RevisionStatus = RevisionStatus.Approved;
            dbContext.Entry(revision).Property(r => r.xmin).OriginalValue = xmin;

            activeEntities.Add(revision);

            if (!await itemSavepoint.SaveAsync(ct))
                continue;

            response.Successful.Add(
                new()
                {
                    Index = i, Id = revision.Id, Status = 200,
                    ConcurrencyToken = revision.xmin.ToString()
                });

            if (activeSalary != null)
                activeSalaries.Remove(activeSalary);
            activeSalaries.Add(newSalary);

            foreach (var completed in activeEntities)
            {
                if (response.Successful.Any(s => s.Id == completed.Id))
                {
                    notifications.Add(() => new SalaryRevisionApprovedEvent
                    {
                        OrganizationId = completed.OrganizationId,
                        BranchId = completed.BranchId,
                        EmployeeId = completed.EmployeeId,
                        RevisionId = completed.Id,
                        EffectiveFrom = completed.EffectiveFrom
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
    BatchApproveSalaryRevisionMapper : Mapper<BatchApproveSalaryRevisionRequest, BatchOperationResponse, SalaryRevision>
{
    public Salary ToSalary(SalaryRevision revision, Guid organizationId, Guid? previousSalaryId)
    {
        return new()
        {
            OrganizationId = organizationId,
            EmployeeId = revision.EmployeeId,
            PreviousSalaryId = previousSalaryId,
            EffectiveFrom = revision.EffectiveFrom,
            AnnualCtc = revision.RevisedCtc,
            Earnings = revision.Components
                               .Where(c => c.ComponentType == PayslipLineItemType.Earning)
                               .Select(c => new SalaryEarning
                               {
                                   OrganizationId = organizationId,
                                   EarningComponentId = c.ComponentId,
                                   CalculationType = c.CalculationType,
                                   Value = c.Value
                               }).ToList(),
            Deductions = revision.Components
                                 .Where(c => c.ComponentType == PayslipLineItemType.Deduction)
                                 .Select(c => new SalaryDeduction
                                 {
                                     OrganizationId = organizationId,
                                     DeductionComponentId = c.ComponentId,
                                     Value = c.Value
                                 }).ToList()
        };
    }
}