using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.TaxDeclarations;

public class RejectTaxDeclarationRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string Reason { get; set; } = string.Empty;
}

public sealed class RejectTaxDeclarationValidator : Validator<RejectTaxDeclarationRequest>
{
    public RejectTaxDeclarationValidator()
    {
        RuleFor(r => r.Reason).NotEmpty()
                              .Must(reason
                                  => reason != null &&
                                     reason.Trim().Length <= InvestmentDeclaration.MaxReturnReasonLength)
                              .WithMessage(
                                  $"Reason must be at most {InvestmentDeclaration.MaxReturnReasonLength} characters.");
    }
}

public class RejectTaxDeclarationEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<RejectTaxDeclarationRequest, TaxDeclarationResponse, RejectTaxDeclarationMapper>
{
    public override void Configure()
    {
        Post("{id}/reject");
        Group<TaxDeclarationGroup>();
        Definition.RequirePermission(AppPermissions.TaxDeclarationsApprove);
    }

    public override async Task HandleAsync(RejectTaxDeclarationRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var declaration = await dbContext.InvestmentDeclarations.AuthorizeScope(
                                             currentUser,
                                             AppPermissions.TaxDeclarationsApprove)
                                         .Include(d => d.Employee).ThenInclude(e => e.User)
                                         .Include(d => d.Employee).ThenInclude(e => e.Branch)
                                         .Include(d => d.Employee).ThenInclude(e => e.Department)
                                         .Include(d => d.Items).ThenInclude(i => i.ProofFile)
                                         .FirstOrDefaultAsync(
                                             d => d.Id == req.Id && d.OrganizationId == organizationId,
                                             ct);

        if (declaration == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (declaration.Status is InvestmentDeclarationStatus.Pending or InvestmentDeclarationStatus.YetToBeConfirmed)
            throw new ApiException(409, $"Cannot reject a declaration that is currently {declaration.Status}.");

        dbContext.RequireVersion(declaration, req.IfMatch);

        Map.UpdateEntity(req, declaration, currentUser.EmployeeId!.Value);

        await dbContext.SaveChangesAsync(ct);

        await new TaxDeclarationRejectedEvent
        {
            OrganizationId = declaration.OrganizationId,
            BranchId = declaration.BranchId,
            EmployeeId = declaration.EmployeeId,
            DeclarationId = declaration.Id,
            FiscalYear = $"{declaration.FiscalPeriod.StartDate.Year}-{declaration.FiscalPeriod.EndDate.Year}"
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        var response = Map.FromEntity(declaration);
        await TaxDeclarationResponseNames.PopulateAsync(dbContext, [response], ct);
        await Send.OkAsync(response, ct);
    }
}

public sealed class
    RejectTaxDeclarationMapper : Mapper<RejectTaxDeclarationRequest, TaxDeclarationResponse, InvestmentDeclaration>
{
    public void UpdateEntity(RejectTaxDeclarationRequest r, InvestmentDeclaration declaration, Guid currentEmployeeId)
    {
        declaration.Status = InvestmentDeclarationStatus.YetToBeConfirmed;
        declaration.ReviewedById = currentEmployeeId;
        declaration.ReturnReason = r.Reason.Trim();
    }

    public override TaxDeclarationResponse FromEntity(InvestmentDeclaration e)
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
            TaxRegime = e.TaxRegime,
            FiscalYear = $"{e.FiscalPeriod.StartDate.Year}-{e.FiscalPeriod.EndDate.Year}",
            Status = e.Status,
            SubmittedOn = e.SubmittedOn,
            ReviewedById = e.ReviewedById,
            ReturnReason = e.ReturnReason,
            Items = e.Items.Select(i => new TaxDeclarationItemDto
            {
                DeletedAt = i.DeletedAt,
                Id = i.Id,
                SectionCategory = i.SectionCategory,
                InvestmentType = i.InvestmentType,
                DeclaredAmount = i.DeclaredAmount,
                ApprovedAmount = i.ApprovedAmount,
                ProofFileId = i.ProofFileId,
                ProofFileName = i.ProofFile?.Name,
                AdditionalDetails = i.AdditionalDetails
            }).ToList(),
            ConcurrencyToken = e.xmin.ToString()
        };
}