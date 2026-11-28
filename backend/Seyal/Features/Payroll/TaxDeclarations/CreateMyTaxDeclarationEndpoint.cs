using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.TaxDeclarations;

public class CreateMyTaxDeclarationEndpoint(AppDbContext dbContext,
                                            ICurrentUserService currentUser,
                                            TimeProvider timeProvider)
    : Endpoint<CreateMyTaxDeclarationRequest, TaxDeclarationResponse, CreateMyTaxDeclarationMapper>
{
    public override void Configure()
    {
        Post("me");
        Group<TaxDeclarationGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CreateMyTaxDeclarationRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        var parsedPeriod = FiscalPeriod.ParseIndianFiscalYear(req.FiscalYear);
        var duplicateExists = await dbContext.InvestmentDeclarations.AuthorizeScope(
                                                 currentUser,
                                                 "",
                                                 true)
                                             .AnyAsync(
                                                 t => t.OrganizationId == organizationId &&
                                                      t.EmployeeId == employeeId &&
                                                      t.FiscalPeriod.StartDate == parsedPeriod.StartDate &&
                                                      t.FiscalPeriod.EndDate == parsedPeriod.EndDate,
                                                 ct);

        if (duplicateExists)
        {
            AddError(r => r.FiscalYear, "A tax declaration for this fiscal year already exists.");
            ThrowIfAnyErrors(409);
        }

        // Validate any attached files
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

        var declaration = Map.ToEntity(req, organizationId, employeeId, timeProvider.GetUtcNow().UtcDateTime);

        dbContext.InvestmentDeclarations.Add(declaration);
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

        var hydratedDeclaration = await dbContext.InvestmentDeclarations
                                                 .Include(d => d.Employee).ThenInclude(e => e.User)
                                                 .Include(d => d.Employee).ThenInclude(e => e.Branch)
                                                 .Include(d => d.Employee).ThenInclude(e => e.Department)
                                                 .Include(d => d.Items).ThenInclude(i => i.ProofFile)
                                                 .AsNoTracking()
                                                 .FirstAsync(d => d.Id == declaration.Id, ct);

        var response = Map.FromEntity(hydratedDeclaration);

        await TaxDeclarationResponseNames.PopulateAsync(dbContext, [response], ct);
        await Send.CreatedAtAsync<GetTaxDeclarationEndpoint>(new { id = declaration.Id }, response, cancellation: ct);
    }
}

public sealed class
    CreateMyTaxDeclarationMapper : Mapper<CreateMyTaxDeclarationRequest, TaxDeclarationResponse, InvestmentDeclaration>
{
    public InvestmentDeclaration ToEntity(CreateMyTaxDeclarationRequest r,
                                          Guid organizationId,
                                          Guid employeeId,
                                          DateTime submittedOn)
    {
        return new()
        {
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            TaxRegime = r.TaxRegime,
            FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear(r.FiscalYear),
            Status = InvestmentDeclarationStatus.Submitted,
            SubmittedOn = submittedOn,
            Items = r.Items.Select(i => new InvestmentDeclarationItem
            {
                SectionCategory = TaxDeclarationMetadataRegistry.GetSection(i.InvestmentType),
                InvestmentType = i.InvestmentType,
                DeclaredAmount = i.DeclaredAmount,
                ApprovedAmount = 0m,
                ProofFileId = i.ProofFileId,
                AdditionalDetails = i.AdditionalDetails
            }).ToList()
        };
    }

    public override TaxDeclarationResponse FromEntity(InvestmentDeclaration hydratedDeclaration)
    {
        return new()
        {
            DeletedAt = hydratedDeclaration.DeletedAt,
            Id = hydratedDeclaration.Id,
            EmployeeId = hydratedDeclaration.EmployeeId,
            EmployeeCode = hydratedDeclaration.Employee.EmployeeCode,
            EmployeeName = hydratedDeclaration.Employee.User is { } u
                               ? $"{u.FirstName} {u.LastName}"
                               : string.Empty,
            BranchId = hydratedDeclaration.BranchId,
            BranchName = hydratedDeclaration.BranchName,
            DepartmentId = hydratedDeclaration.DepartmentId,
            DepartmentName = hydratedDeclaration.DepartmentName,
            TaxRegime = hydratedDeclaration.TaxRegime,
            FiscalYear =
                $"{hydratedDeclaration.FiscalPeriod.StartDate.Year}-{hydratedDeclaration.FiscalPeriod.EndDate.Year}",
            Status = hydratedDeclaration.Status,
            SubmittedOn = hydratedDeclaration.SubmittedOn,
            Items = hydratedDeclaration.Items.Select(i => new TaxDeclarationItemDto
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
            ConcurrencyToken = hydratedDeclaration.xmin.ToString()
        };
    }
}