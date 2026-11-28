using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.SalaryRevisions;

public class UpdateSalaryRevisionEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<UpdateSalaryRevisionRequest, SalaryRevisionResponse, UpdateSalaryRevisionMapper>
{
    public override void Configure()
    {
        Patch("{id}");
        Group<SalaryRevisionGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage);
    }

    public override async Task HandleAsync(UpdateSalaryRevisionRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var revision = await dbContext.SalaryRevisions.AuthorizeScope(
                                          currentUser,
                                          AppPermissions.PayrollManage)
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

        if (revision.RevisionStatus != RevisionStatus.Pending)
        {
            throw new ApiException(
                409,
                $"Cannot update a salary revision that is currently {revision.RevisionStatus}. Only Pending revisions can be updated.");
        }

        dbContext.RequireVersion(revision, req.IfMatch);

        var activeSalary = await dbContext.Salaries
                                          .AsNoTracking()
                                          .FirstOrDefaultAsync(
                                              s => s.EmployeeId == revision.EmployeeId && s.EffectiveTo == null,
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

        Map.UpdateEntity(req, revision, previousCtc, changeInPercentage);

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(revision);
        await SalaryRevisionResponseNames.PopulateAsync(dbContext, [response], ct);
        await Send.OkAsync(response, ct);
    }
}

public sealed class
    UpdateSalaryRevisionMapper : Mapper<UpdateSalaryRevisionRequest, SalaryRevisionResponse, SalaryRevision>
{
    public SalaryRevision UpdateEntity(UpdateSalaryRevisionRequest r,
                                       SalaryRevision revision,
                                       decimal previousCtc,
                                       decimal changeInPercentage)
    {
        revision.EffectiveFrom = r.EffectiveFrom;
        revision.PayoutMonth = r.PayoutMonth;
        revision.PreviousCtc = previousCtc;
        revision.RevisedCtc = r.RevisedCtc;
        revision.ChangeInPercentage = Math.Round(changeInPercentage, 2);

        revision.Components = r.Components.Select(c => new SalaryRevisionComponentSnapshot
        {
            ComponentId = c.ComponentId,
            ComponentType = c.ComponentType,
            CalculationType = c.CalculationType,
            Value = c.Value
        }).ToList();

        return revision;
    }

    public override SalaryRevisionResponse FromEntity(SalaryRevision e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            EmployeeId = e.EmployeeId,
            EmployeeCode = e.Employee.EmployeeCode,
            EmployeeName = e.Employee.User is { } user ? user.FirstName + " " + user.LastName : string.Empty,
            BranchId = e.BranchId,
            BranchName = e.BranchName,
            DepartmentId = e.DepartmentId,
            DepartmentName = e.DepartmentName,
            EffectiveFrom = e.EffectiveFrom,
            PayoutMonth = e.PayoutMonth,
            PreviousCtc = e.PreviousCtc,
            RevisedCtc = e.RevisedCtc,
            RevisionStatus = e.RevisionStatus,
            ChangeInPercentage = e.ChangeInPercentage,
            Components = e.Components.Select(c => new SalaryRevisionComponentDto
            {
                ComponentId = c.ComponentId,
                ComponentType = c.ComponentType,
                CalculationType = c.CalculationType,
                Value = c.Value
            }).ToList(),
            ConcurrencyToken = e.xmin.ToString()
        };
}