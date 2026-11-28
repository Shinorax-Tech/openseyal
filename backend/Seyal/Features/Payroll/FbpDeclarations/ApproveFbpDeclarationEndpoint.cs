using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.FbpDeclarations;

public class ApproveFbpDeclarationEndpoint(AppDbContext dbContext,
                                           ICurrentUserService currentUser,
                                           FbpPoolCalculator pool)
    : Endpoint<ApproveFbpDeclarationRequest, FbpDeclarationResponse, ApproveFbpDeclarationMapper>
{
    public override void Configure()
    {
        Post("{id}/approve");
        Group<FbpDeclarationGroup>();
        Definition.RequirePermission(AppPermissions.PayrollApprove);
    }

    public override async Task HandleAsync(ApproveFbpDeclarationRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var declaration = await dbContext.EmployeeFbpDeclarations.AuthorizeScope(
                                             currentUser,
                                             AppPermissions.PayrollApprove)
                                         .Include(f => f.Employee).ThenInclude(e => e.User)
                                         .Include(f => f.Employee).ThenInclude(e => e.Branch)
                                         .Include(f => f.Employee).ThenInclude(e => e.Department)
                                         .FirstOrDefaultAsync(
                                             f => f.Id == req.Id && f.OrganizationId == organizationId,
                                             ct);

        if (declaration == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (declaration.EmployeeId == currentUser.EmployeeId &&
            !currentUser.GetScope(AppPermissions.PayrollApprove).IsGlobal)
            throw new ApiException(403, "You cannot approve your own FBP declaration.");

        if (declaration.Status != FbpDeclarationStatus.Submitted)
        {
            throw new ApiException(
                409,
                $"Cannot approve an FBP declaration that is currently {declaration.Status}. It must be Submitted.");
        }

        dbContext.RequireVersion(declaration, req.IfMatch);

        var payrollLimit = await pool.GetLimitAsync(
                               organizationId,
                               declaration.EmployeeId,
                               declaration.FiscalPeriod,
                               ct);

        if (!FbpApprovalAmounts.TryResolve(
                declaration,
                req.Allocations,
                payrollLimit,
                out var allocations,
                out var error))
            throw new ApiException(400, error, nameof(req.Allocations));

        FbpApprovalAmounts.Apply(declaration, allocations);

        // Seed ReimbursementBalances for the fiscal year
        foreach (var alloc in declaration.Allocations)
        {
            var existingBalance = await dbContext.ReimbursementBalances
                                                 .FirstOrDefaultAsync(
                                                     b => b.OrganizationId == organizationId &&
                                                          b.EmployeeId == declaration.EmployeeId &&
                                                          b.ReimbursementComponentId ==
                                                          alloc.ReimbursementComponentId &&
                                                          b.FiscalPeriod.StartDate ==
                                                          declaration.FiscalPeriod.StartDate &&
                                                          b.FiscalPeriod.EndDate == declaration.FiscalPeriod.EndDate,
                                                     ct);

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
            }
            else
                existingBalance.TotalAllotted = alloc.ApprovedAmount;
        }

        await dbContext.SaveChangesAsync(ct);

        await new FbpDeclarationApprovedEvent
        {
            OrganizationId = declaration.OrganizationId,
            BranchId = declaration.BranchId,
            EmployeeId = declaration.EmployeeId,
            DeclarationId = declaration.Id,
            FiscalYear = $"{declaration.FiscalPeriod.StartDate.Year}-{declaration.FiscalPeriod.EndDate.Year}"
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        var response = Map.FromEntity(declaration);
        await FbpResponseNames.PopulateAsync(dbContext, [response], ct);
        await Send.OkAsync(response, ct);
    }
}

public sealed class
    ApproveFbpDeclarationMapper : Mapper<ApproveFbpDeclarationRequest, FbpDeclarationResponse, EmployeeFbpDeclaration>
{
    public override FbpDeclarationResponse FromEntity(EmployeeFbpDeclaration e)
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
            FiscalYear = $"{e.FiscalPeriod.StartDate.Year}-{e.FiscalPeriod.EndDate.Year}",
            RejectionReason = e.RejectionReason,
            Status = e.Status, TotalFbpPool = e.TotalFbpPool, TotalAllocated = e.TotalAllocated,
            Allocations = e.Allocations.Select(a => new FbpAllocationDto
            {
                ReimbursementComponentId = a.ReimbursementComponentId,
                DeclaredAmount = a.DeclaredAmount,
                ApprovedAmount = a.ApprovedAmount
            }).ToList(),
            ConcurrencyToken = e.xmin.ToString()
        };
}