using Seyal.Data;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.FbpDeclarations;

public class UpdateMyFbpDeclarationEndpoint(AppDbContext dbContext,
                                            ICurrentUserService currentUser,
                                            FbpPoolCalculator pool)
    : Endpoint<UpdateMyFbpDeclarationRequest, FbpDeclarationResponse, UpdateMyFbpDeclarationMapper>
{
    public override void Configure()
    {
        Patch("me/{id}");
        Group<FbpDeclarationGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(UpdateMyFbpDeclarationRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        var declaration = await dbContext.EmployeeFbpDeclarations.AuthorizeScope(
                                             currentUser,
                                             "",
                                             true)
                                         .Include(f => f.Employee).ThenInclude(e => e.User)
                                         .Include(f => f.Employee).ThenInclude(e => e.Branch)
                                         .Include(f => f.Employee).ThenInclude(e => e.Department)
                                         .FirstOrDefaultAsync(
                                             f => f.Id == req.Id &&
                                                  f.OrganizationId == organizationId &&
                                                  f.EmployeeId == employeeId,
                                             ct);

        if (declaration == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (declaration.Status is FbpDeclarationStatus.Submitted or FbpDeclarationStatus.Approved)
            throw new ApiException(409, $"Cannot modify an FBP declaration that is currently {declaration.Status}.");

        dbContext.RequireVersion(declaration, req.IfMatch);

        var componentIds = req.Allocations.Select(a => a.ReimbursementComponentId).ToList();
        var validComponents = await ReimbursementClaimQueries.ClaimableComponents(dbContext, organizationId)
                                                             .Where(c => componentIds.Contains(c.Id) &&
                                                                         c.IsFbpComponent)
                                                             .Select(c => c.Id)
                                                             .ToListAsync(ct);

        if (validComponents.Count != componentIds.Count)
        {
            throw new ApiException(
                400,
                "One or more allocated components are invalid, inactive, or not FBP eligible.",
                "Allocations");
        }

        var payrollLimit = await pool.GetLimitAsync(organizationId, employeeId, declaration.FiscalPeriod, ct);

        if (req.TotalFbpPool > payrollLimit)
        {
            throw new ApiException(
                400,
                "Total FBP pool cannot exceed the employee's fiscal-year payroll FBP pool.",
                nameof(req.TotalFbpPool));
        }

        Map.UpdateEntity(req, declaration);

        await dbContext.SaveChangesAsync(ct);

        if (declaration.Status == FbpDeclarationStatus.Submitted)
        {
            await new FbpDeclarationSubmittedEvent
            {
                OrganizationId = declaration.OrganizationId,
                BranchId = declaration.BranchId,
                EmployeeId = declaration.EmployeeId,
                DeclarationId = declaration.Id,
                FiscalYear = $"{declaration.FiscalPeriod.StartDate.Year}-{declaration.FiscalPeriod.EndDate.Year}",
                TotalAllocated = declaration.TotalAllocated
            }.PublishAsync(Mode.WaitForNone, CancellationToken.None);
        }

        var response = Map.FromEntity(declaration);
        await FbpResponseNames.PopulateAsync(dbContext, [response], ct);
        await Send.OkAsync(response, ct);
    }
}

public sealed class
    UpdateMyFbpDeclarationMapper : Mapper<UpdateMyFbpDeclarationRequest, FbpDeclarationResponse, EmployeeFbpDeclaration>
{
    public override EmployeeFbpDeclaration UpdateEntity(UpdateMyFbpDeclarationRequest r,
                                                        EmployeeFbpDeclaration declaration)
    {
        declaration.Status = r.Status;
        declaration.RejectionReason = null;
        declaration.TotalFbpPool = r.TotalFbpPool;
        declaration.TotalAllocated = r.Allocations.Sum(a => a.DeclaredAmount);
        declaration.Allocations = r.Allocations.Select(a => new FbpAllocationSnapshot
        {
            ReimbursementComponentId = a.ReimbursementComponentId,
            DeclaredAmount = a.DeclaredAmount,
            ApprovedAmount = 0m // Reset on re-submission
        }).ToList();

        return declaration;
    }

    public override FbpDeclarationResponse FromEntity(EmployeeFbpDeclaration e)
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
            FiscalYear = $"{e.FiscalPeriod.StartDate.Year}-{e.FiscalPeriod.EndDate.Year}",
            RejectionReason = e.RejectionReason,
            Status = e.Status,
            TotalFbpPool = e.TotalFbpPool,
            TotalAllocated = e.TotalAllocated,
            Allocations = e.Allocations.Select(a => new FbpAllocationDto
            {
                ReimbursementComponentId = a.ReimbursementComponentId,
                DeclaredAmount = a.DeclaredAmount,
                ApprovedAmount = a.ApprovedAmount
            }).ToList(),
            ConcurrencyToken = e.xmin.ToString()
        };
}