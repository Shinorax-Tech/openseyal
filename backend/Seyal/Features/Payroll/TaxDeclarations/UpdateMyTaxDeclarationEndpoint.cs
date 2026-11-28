using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.TaxDeclarations;

public class UpdateMyTaxDeclarationEndpoint(AppDbContext dbContext,
                                            ICurrentUserService currentUser,
                                            TimeProvider timeProvider)
    : Endpoint<UpdateMyTaxDeclarationRequest, TaxDeclarationResponse, UpdateMyTaxDeclarationMapper>
{
    public override void Configure()
    {
        Patch("me/{id}");
        Group<TaxDeclarationGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(UpdateMyTaxDeclarationRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        var declaration = await dbContext.InvestmentDeclarations.AuthorizeScope(
                                             currentUser,
                                             "",
                                             true)
                                         .Include(d => d.Items)
                                         .Include(d => d.Employee).ThenInclude(e => e.User)
                                         .Include(d => d.Employee).ThenInclude(e => e.Branch)
                                         .Include(d => d.Employee).ThenInclude(e => e.Department)
                                         .Include(d => d.Items).ThenInclude(i => i.ProofFile)
                                         .FirstOrDefaultAsync(
                                             d => d.Id == req.Id &&
                                                  d.OrganizationId == organizationId &&
                                                  d.EmployeeId == employeeId,
                                             ct);

        if (declaration == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (declaration.Status is not (InvestmentDeclarationStatus.Pending or
                                       InvestmentDeclarationStatus.YetToBeConfirmed))
            throw new ApiException(409, "Cannot modify an investment declaration that is currently in review.");

        dbContext.RequireVersion(declaration, req.IfMatch);

        var fileIds = req.Items.Where(i => i.ProofFileId.HasValue).Select(i => i.ProofFileId!.Value).ToList();

        if (fileIds.Count > 0)
        {
            var validFileCount = await dbContext.Files
                                                .CountAsync(
                                                    f => f.OrganizationId == organizationId &&
                                                         f.EmployeeId == employeeId &&
                                                         f.Purpose == FilePurpose.TaxProof &&
                                                         fileIds.Contains(f.Id),
                                                    ct);

            if (validFileCount != fileIds.Count)
            {
                throw new ApiException(
                    400,
                    "One or more proof files are invalid, do not belong to you, or have the incorrect file purpose.");
            }
        }

        Map.UpdateEntity(req, declaration, timeProvider.GetUtcNow().UtcDateTime);

        var now = timeProvider.GetUtcNow().UtcDateTime;

        foreach (var existingItem in declaration.Items.ToList())
            existingItem.DeletedAt = now;
        var newItems = Map.MapItems(req);

        foreach (var newItem in newItems)
        {
            declaration.Items.Add(newItem);
            dbContext.Entry(newItem).State = EntityState.Added;
        }

        await dbContext.SaveChangesAsync(ct);

        await new TaxDeclarationSubmittedEvent
        {
            OrganizationId = declaration.OrganizationId,
            BranchId = declaration.BranchId,
            EmployeeId = declaration.EmployeeId,
            DeclarationId = declaration.Id,
            FiscalYear = $"{declaration.FiscalPeriod.StartDate.Year}-{declaration.FiscalPeriod.EndDate.Year}",
            TaxRegime = declaration.TaxRegime
        }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

        var response = Map.FromEntity(declaration);
        await TaxDeclarationResponseNames.PopulateAsync(dbContext, [response], ct);
        await Send.OkAsync(response, ct);
    }
}

public sealed class
    UpdateMyTaxDeclarationMapper : Mapper<UpdateMyTaxDeclarationRequest, TaxDeclarationResponse, InvestmentDeclaration>
{
    public void UpdateEntity(UpdateMyTaxDeclarationRequest r, InvestmentDeclaration declaration, DateTime submittedOn)
    {
        declaration.TaxRegime = r.TaxRegime;
        declaration.Status = InvestmentDeclarationStatus.Submitted;
        declaration.ReturnReason = null;
        declaration.SubmittedOn = submittedOn;
    }

    public List<InvestmentDeclarationItem> MapItems(UpdateMyTaxDeclarationRequest r)
    {
        return r.Items.Select(itemDto => new InvestmentDeclarationItem
        {
            SectionCategory = TaxDeclarationMetadataRegistry.GetSection(itemDto.InvestmentType),
            InvestmentType = itemDto.InvestmentType,
            DeclaredAmount = itemDto.DeclaredAmount,
            ApprovedAmount = 0m,
            ProofFileId = itemDto.ProofFileId,
            AdditionalDetails = itemDto.AdditionalDetails
        }).ToList();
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