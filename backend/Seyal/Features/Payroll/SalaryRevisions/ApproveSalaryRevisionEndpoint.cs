using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.SalaryRevisions;

public class ApproveSalaryRevisionRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class ApproveSalaryRevisionEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<ApproveSalaryRevisionRequest, SalaryRevisionResponse, ApproveSalaryRevisionMapper>
{
    public override void Configure()
    {
        Post("{id}/approve");
        Group<SalaryRevisionGroup>();
        Definition.RequirePermission(AppPermissions.PayrollApprove);
    }

    public override async Task HandleAsync(ApproveSalaryRevisionRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var revision = await dbContext.SalaryRevisions.AuthorizeScope(
                                          currentUser,
                                          AppPermissions.PayrollApprove)
                                      .Include(r => r.Employee).ThenInclude(e => e.User)
                                      .Include(r => r.Employee).ThenInclude(e => e.Branch)
                                      .Include(r => r.Employee).ThenInclude(e => e.Department)
                                      .FirstOrDefaultAsync(
                                          r => r.Id == req.Id && r.OrganizationId == organizationId,
                                          ct);

        if (revision == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (revision.EmployeeId == currentUser.EmployeeId &&
            !currentUser.GetScope(AppPermissions.PayrollApprove).IsGlobal)
            throw new ApiException(403, "You cannot approve your own salary revision.");

        if (revision.RevisionStatus != RevisionStatus.Pending)
        {
            throw new ApiException(
                409,
                $"Cannot approve a salary revision that is currently {revision.RevisionStatus}. It must be Pending.");
        }

        dbContext.RequireVersion(revision, req.IfMatch);

        if (revision.Components.Any(c => !SalaryRevisionComponentRules.IsSupported(c.ComponentType, c.CalculationType)))
            throw new ApiException(409, SalaryRevisionComponentRules.SupportedComponentsMessage, "Components");

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

        // Find the employee's currently active salary (where EffectiveTo is null)
        var activeSalary = await dbContext.Salaries
                                          .FirstOrDefaultAsync(
                                              s => s.EmployeeId == revision.EmployeeId && s.EffectiveTo == null,
                                              ct);

        if (activeSalary != null)
        {
            currentUser.EnsureScope(
                AppPermissions.PayrollApprove,
                activeSalary.BranchId,
                activeSalary.DepartmentId);

            if (revision.EffectiveFrom <= activeSalary.EffectiveFrom)
            {
                throw new ApiException(
                    409,
                    "Cannot apply this revision. A newer or conflicting active salary already exists that starts after this revision's effective date.");
            }

            // Close the old salary timeline
            activeSalary.EffectiveTo = revision.EffectiveFrom.AddDays(-1);

            // Recalculate metrics just in case the active salary changed while this revision was pending
            revision.PreviousCtc = activeSalary.AnnualCtc;

            if (revision.PreviousCtc > 0)
            {
                var change = (revision.RevisedCtc - revision.PreviousCtc) / revision.PreviousCtc * 100m;
                revision.ChangeInPercentage = Math.Round(change, 2);
            }
        }

        // Create the new Salary record
        var newSalary = Map.ToSalary(revision, organizationId, activeSalary?.Id);

        dbContext.Salaries.Add(newSalary);

        // Mark Revision as Approved
        revision.RevisionStatus = RevisionStatus.Approved;

        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        await new SalaryRevisionApprovedEvent
        {
            OrganizationId = revision.OrganizationId,
            BranchId = revision.BranchId,
            EmployeeId = revision.EmployeeId,
            RevisionId = revision.Id,
            EffectiveFrom = revision.EffectiveFrom
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        var response = Map.FromEntity(revision);
        await SalaryRevisionResponseNames.PopulateAsync(dbContext, [response], ct);
        await Send.OkAsync(response, ct);
    }
}

public sealed class
    ApproveSalaryRevisionMapper : Mapper<ApproveSalaryRevisionRequest, SalaryRevisionResponse, SalaryRevision>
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

    public override SalaryRevisionResponse FromEntity(SalaryRevision e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id, EmployeeId = e.EmployeeId,
            EmployeeCode = e.Employee.EmployeeCode,
            EmployeeName = e.Employee.User is { } user ? user.FirstName + " " + user.LastName : string.Empty,
            BranchId = e.BranchId,
            BranchName = e.BranchName,
            DepartmentId = e.DepartmentId,
            DepartmentName = e.DepartmentName,
            EffectiveFrom = e.EffectiveFrom, PayoutMonth = e.PayoutMonth,
            PreviousCtc = e.PreviousCtc, RevisedCtc = e.RevisedCtc,
            RevisionStatus = e.RevisionStatus, ChangeInPercentage = e.ChangeInPercentage,
            Components = e.Components.Select(c => new SalaryRevisionComponentDto
            {
                ComponentId = c.ComponentId, ComponentType = c.ComponentType,
                CalculationType = c.CalculationType, Value = c.Value
            }).ToList(),
            ConcurrencyToken = e.xmin.ToString()
        };
}