using System.ComponentModel.DataAnnotations;
using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.FbpDeclarations;

public class RejectFbpDeclarationRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    [Required]
    public string Reason { get; set; } = string.Empty;
}

public sealed class RejectFbpDeclarationValidator : Validator<RejectFbpDeclarationRequest>
{
    public RejectFbpDeclarationValidator()
    {
        RuleFor(r => r.Reason).Cascade(CascadeMode.Stop)
                              .NotEmpty()
                              .Must(reason => reason.Trim().Length <= EmployeeFbpDeclaration.MaxRejectionReasonLength)
                              .WithMessage(
                                  $"Reason must be at most {EmployeeFbpDeclaration.MaxRejectionReasonLength} characters.");
    }
}

public class RejectFbpDeclarationEndpoint(AppDbContext dbContext,
                                          ICurrentUserService currentUser)
    : Endpoint<RejectFbpDeclarationRequest, FbpDeclarationResponse, RejectFbpDeclarationMapper>
{
    public override void Configure()
    {
        Post("{id}/reject");
        Group<FbpDeclarationGroup>();
        Definition.RequirePermission(AppPermissions.PayrollApprove);
    }

    public override async Task HandleAsync(RejectFbpDeclarationRequest req, CancellationToken ct)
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

        if (declaration.Status != FbpDeclarationStatus.Submitted)
            throw new ApiException(409, $"Cannot reject an FBP declaration that is currently {declaration.Status}.");

        dbContext.RequireVersion(declaration, req.IfMatch);

        Map.UpdateEntity(req, declaration);

        await dbContext.SaveChangesAsync(ct);

        await new FbpDeclarationRejectedEvent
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
    RejectFbpDeclarationMapper : Mapper<RejectFbpDeclarationRequest, FbpDeclarationResponse, EmployeeFbpDeclaration>
{
    public override EmployeeFbpDeclaration UpdateEntity(RejectFbpDeclarationRequest r, EmployeeFbpDeclaration e)
    {
        e.Status = FbpDeclarationStatus.Rejected;
        e.RejectionReason = r.Reason.Trim();

        return e;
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