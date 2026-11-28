using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.TaxDeclarations;

public class ApproveTaxDeclarationEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<ApproveTaxDeclarationRequest, TaxDeclarationResponse, ApproveTaxDeclarationMapper>
{
    public override void Configure()
    {
        Post("{id}/approve");
        Group<TaxDeclarationGroup>();
        Definition.RequirePermission(AppPermissions.TaxDeclarationsApprove);
    }

    public override async Task HandleAsync(ApproveTaxDeclarationRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var declaration = await dbContext.InvestmentDeclarations.AuthorizeScope(
                                             currentUser,
                                             AppPermissions.TaxDeclarationsApprove)
                                         .Include(d => d.Items)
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

        if (declaration.EmployeeId == currentUser.EmployeeId &&
            !currentUser.GetScope(AppPermissions.TaxDeclarationsApprove).IsGlobal)
            throw new ApiException(403, "You cannot approve your own tax declaration.");

        if (declaration.Status != InvestmentDeclarationStatus.Submitted)
        {
            throw new ApiException(
                409,
                $"Cannot approve a POI that is currently {declaration.Status}. It must be Submitted.");
        }

        dbContext.RequireVersion(declaration, req.IfMatch);

        Map.UpdateEntity(req, declaration, currentUser.EmployeeId!.Value);

        await dbContext.SaveChangesAsync(ct);

        await new TaxDeclarationApprovedEvent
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
    ApproveTaxDeclarationMapper : Mapper<ApproveTaxDeclarationRequest, TaxDeclarationResponse, InvestmentDeclaration>
{
    public void UpdateEntity(ApproveTaxDeclarationRequest r, InvestmentDeclaration declaration, Guid currentEmployeeId)
    {
        var overrideDict = r.Items.ToDictionary(i => i.ItemId, i => i.ApprovedAmount);

        foreach (var item in declaration.Items)
        {
            item.ApprovedAmount = overrideDict.TryGetValue(item.Id, out var manualOverride)
                                      ? Math.Min(manualOverride, item.DeclaredAmount)
                                      : item.DeclaredAmount;
        }

        declaration.Status = InvestmentDeclarationStatus.Reviewed;
        declaration.ReviewedById = currentEmployeeId;
    }

    public override TaxDeclarationResponse FromEntity(InvestmentDeclaration e)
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
            TaxRegime = e.TaxRegime,
            FiscalYear = $"{e.FiscalPeriod.StartDate.Year}-{e.FiscalPeriod.EndDate.Year}",
            Status = e.Status, SubmittedOn = e.SubmittedOn, ReviewedById = e.ReviewedById,
            Items = e.Items.Select(i => new TaxDeclarationItemDto
            {
                DeletedAt = i.DeletedAt,
                Id = i.Id, SectionCategory = i.SectionCategory, InvestmentType = i.InvestmentType,
                DeclaredAmount = i.DeclaredAmount, ApprovedAmount = i.ApprovedAmount,
                ProofFileId = i.ProofFileId, ProofFileName = i.ProofFile?.Name,
                AdditionalDetails = i.AdditionalDetails
            }).ToList(),
            ConcurrencyToken = e.xmin.ToString()
        };
}