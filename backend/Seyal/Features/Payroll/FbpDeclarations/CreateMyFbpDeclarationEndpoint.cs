using Seyal.Data;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.FbpDeclarations;

public class CreateMyFbpDeclarationEndpoint(AppDbContext dbContext,
                                            ICurrentUserService currentUser,
                                            FbpPoolCalculator pool)
    : Endpoint<CreateMyFbpDeclarationRequest, FbpDeclarationResponse, CreateMyFbpDeclarationMapper>
{
    public override void Configure()
    {
        Post("me");
        Group<FbpDeclarationGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CreateMyFbpDeclarationRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        var parsedPeriod = FiscalPeriod.ParseIndianFiscalYear(req.FiscalYear);
        var duplicateExists = await dbContext.EmployeeFbpDeclarations.AuthorizeScope(
                                                 currentUser,
                                                 "",
                                                 true)
                                             .AnyAsync(
                                                 f => f.OrganizationId == organizationId &&
                                                      f.EmployeeId == employeeId &&
                                                      f.FiscalPeriod.StartDate == parsedPeriod.StartDate &&
                                                      f.FiscalPeriod.EndDate == parsedPeriod.EndDate,
                                                 ct);

        if (duplicateExists)
        {
            AddError(r => r.FiscalYear, "An FBP declaration for this fiscal year already exists.");
            ThrowIfAnyErrors(409);
        }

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

        var payrollLimit = await pool.GetLimitAsync(organizationId, employeeId, parsedPeriod, ct);

        if (req.TotalFbpPool > payrollLimit)
        {
            throw new ApiException(
                400,
                "Total FBP pool cannot exceed the employee's fiscal-year payroll FBP pool.",
                nameof(req.TotalFbpPool));
        }

        var declaration = Map.ToEntity(req, currentUser.OrganizationId!.Value, currentUser.EmployeeId!.Value);

        dbContext.EmployeeFbpDeclarations.Add(declaration);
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

        declaration.Employee = await dbContext.Employees
                                              .Include(e => e.User)
                                              .Include(e => e.Branch)
                                              .Include(e => e.Department)
                                              .FirstAsync(e => e.Id == employeeId, ct);
        var response = Map.FromEntity(declaration);

        await FbpResponseNames.PopulateAsync(dbContext, [response], ct);
        await Send.CreatedAtAsync<GetFbpDeclarationEndpoint>(new { id = declaration.Id }, response, cancellation: ct);
    }
}

public sealed class
    CreateMyFbpDeclarationMapper : Mapper<CreateMyFbpDeclarationRequest, FbpDeclarationResponse, EmployeeFbpDeclaration>
{
    public EmployeeFbpDeclaration ToEntity(CreateMyFbpDeclarationRequest r, Guid organizationId, Guid employeeId)
    {
        var totalAllocated = r.Allocations.Sum(a => a.DeclaredAmount);

        return new()
        {
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear(r.FiscalYear),
            Status = r.Status,
            TotalFbpPool = r.TotalFbpPool,
            TotalAllocated = totalAllocated,
            Allocations = r.Allocations.Select(a => new FbpAllocationSnapshot
            {
                ReimbursementComponentId = a.ReimbursementComponentId,
                DeclaredAmount = a.DeclaredAmount,
                ApprovedAmount = 0m
            }).ToList()
        };
    }

    public override FbpDeclarationResponse FromEntity(EmployeeFbpDeclaration e)
    {
        return new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            EmployeeId = e.EmployeeId,
            EmployeeCode = e.Employee.EmployeeCode,
            EmployeeName = e.Employee.User is { } u ? u.FirstName + " " + u.LastName : string.Empty,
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
}