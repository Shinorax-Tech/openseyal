using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.SalaryRevisions;

public class CreateSalaryRevisionEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<CreateSalaryRevisionRequest, SalaryRevisionResponse, CreateSalaryRevisionMapper>
{
    public override void Configure()
    {
        Post("");
        Group<SalaryRevisionGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage);
        ClaimsAll("seyal_user_id", "organization_id");
    }

    public override async Task HandleAsync(CreateSalaryRevisionRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var employee = await dbContext.Employees.AuthorizeScopeAtDate(
                                          currentUser,
                                          AppPermissions.PayrollManage,
                                          req.EffectiveFrom)
                                      .Include(e => e.User)
                                      .Include(e => e.Branch)
                                      .Include(e => e.Department)
                                      .FirstOrDefaultAsync(
                                          e => e.Id == req.EmployeeId && e.OrganizationId == organizationId,
                                          ct);

        if (employee == null)
            throw new ApiException(400, "Employee not found.", "EmployeeId");

        var activeSalary = await dbContext.Salaries
                                          .AsNoTracking()
                                          .FirstOrDefaultAsync(
                                              s => s.EmployeeId == req.EmployeeId && s.EffectiveTo == null,
                                              ct);

        if (activeSalary != null && req.EffectiveFrom <= activeSalary.EffectiveFrom)
        {
            throw new ApiException(
                400,
                "EffectiveFrom must be later than the current active salary's effective date.",
                "EffectiveFrom");
        }

        // Validate Component IDs exist
        var reqComponentIds = req.Components.Select(c => c.ComponentId).Distinct().ToList();
        var earningIds = await dbContext.EarningComponents
                                        .Where(c => c.OrganizationId == organizationId &&
                                                    reqComponentIds.Contains(c.Id))
                                        .Select(c => c.Id).ToListAsync(ct);
        var deductionIds = await dbContext.DeductionComponents
                                          .Where(c => c.OrganizationId == organizationId &&
                                                      reqComponentIds.Contains(c.Id))
                                          .Select(c => c.Id).ToListAsync(ct);

        if (req.Components.Any(c => c.ComponentType == PayslipLineItemType.Earning
                                        ? !earningIds.Contains(c.ComponentId)
                                        : !deductionIds.Contains(c.ComponentId)))
            throw new ApiException(400, "One or more components are invalid or do not exist.", "Components");

        var previousCtc = activeSalary?.AnnualCtc ?? 0m;
        var changeInPercentage = previousCtc > 0
                                     ? (req.RevisedCtc - previousCtc) / previousCtc * 100m
                                     : 0m;

        var revision = Map.ToEntity(req, organizationId, previousCtc, changeInPercentage);

        dbContext.SalaryRevisions.Add(revision);
        await dbContext.SaveChangesAsync(ct);

        await new SalaryRevisionCreatedEvent
        {
            OrganizationId = revision.OrganizationId,
            BranchId = revision.BranchId,
            EmployeeId = revision.EmployeeId,
            RevisionId = revision.Id,
            EffectiveFrom = revision.EffectiveFrom
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        var employeeName = employee.User.FirstName + " " + employee.User.LastName;
        var response = Map.FromEntity(revision, employeeName, employee.EmployeeCode, employee);
        await SalaryRevisionResponseNames.PopulateAsync(dbContext, [response], ct);

        await Send.CreatedAtAsync<GetSalaryRevisionEndpoint>(new { id = revision.Id }, response, cancellation: ct);
    }
}

public sealed class
    CreateSalaryRevisionMapper : Mapper<CreateSalaryRevisionRequest, SalaryRevisionResponse, SalaryRevision>
{
    public SalaryRevision ToEntity(CreateSalaryRevisionRequest r,
                                   Guid organizationId,
                                   decimal previousCtc,
                                   decimal changeInPercentage)
    {
        return new()
        {
            OrganizationId = organizationId,
            EmployeeId = r.EmployeeId,
            EffectiveFrom = r.EffectiveFrom,
            PayoutMonth = r.PayoutMonth,
            PreviousCtc = previousCtc,
            RevisedCtc = r.RevisedCtc,
            ChangeInPercentage = Math.Round(changeInPercentage, 2),
            RevisionStatus = RevisionStatus.Pending,
            Components = r.Components.Select(c => new SalaryRevisionComponentSnapshot
            {
                ComponentId = c.ComponentId,
                ComponentType = c.ComponentType,
                CalculationType = c.CalculationType,
                Value = c.Value
            }).ToList()
        };
    }

    public SalaryRevisionResponse FromEntity(SalaryRevision revision,
                                             string employeeName,
                                             string? employeeCode = null,
                                             Employee? employee = null)
    {
        return new()
        {
            DeletedAt = revision.DeletedAt,
            Id = revision.Id,
            EmployeeId = revision.EmployeeId,
            EmployeeCode = employeeCode,
            EmployeeName = employeeName,
            BranchId = revision.BranchId,
            BranchName = revision.BranchName,
            DepartmentId = employee?.DepartmentId,
            DepartmentName = employee?.Department?.Name,
            EffectiveFrom = revision.EffectiveFrom,
            PayoutMonth = revision.PayoutMonth,
            PreviousCtc = revision.PreviousCtc,
            RevisedCtc = revision.RevisedCtc,
            ChangeInPercentage = revision.ChangeInPercentage,
            RevisionStatus = revision.RevisionStatus,
            Components = revision.Components.Select(c => new SalaryRevisionComponentDto
            {
                ComponentId = c.ComponentId,
                ComponentType = c.ComponentType,
                CalculationType = c.CalculationType,
                Value = c.Value
            }).ToList(),
            ConcurrencyToken = revision.xmin.ToString()
        };
    }
}