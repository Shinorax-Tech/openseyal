using System.Linq.Expressions;
using System.Text.RegularExpressions;
using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Investments;
using Seyal.Domain.Enums;

namespace Seyal.Features.Payroll.TaxDeclarations;

public class TaxDeclarationItemDto
{
    public DateTime? DeletedAt { get; set; }
    public Guid? Id { get; set; }
    public SectionCategory SectionCategory { get; set; }
    public InvestmentType InvestmentType { get; set; }
    public decimal DeclaredAmount { get; set; }
    public decimal ApprovedAmount { get; set; }
    public Guid? ProofFileId { get; set; }
    public string? ProofFileName { get; set; }

    public Dictionary<string, string> AdditionalDetails { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

[ApiResource("InvestmentDeclarations")]
public class TaxDeclarationResponse
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public Guid EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string EmployeeName { get; set; } = string.Empty;
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public TaxRegime TaxRegime { get; set; }
    public string FiscalYear { get; set; } = string.Empty;
    public InvestmentDeclarationStatus Status { get; set; }
    public DateTime SubmittedOn { get; set; }
    public Guid? ReviewedById { get; set; }
    public string? ReviewedByName { get; set; }
    public string? ReturnReason { get; set; }
    public List<TaxDeclarationItemDto> Items { get; set; } = [];

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    public static Expression<Func<InvestmentDeclaration, TaxDeclarationResponse>> Projection(bool includeDetails = true)
        => e => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            EmployeeId = e.EmployeeId,
            EmployeeCode = e.Employee.EmployeeCode,
            EmployeeName = e.Employee.User.FirstName + " " + e.Employee.User.LastName,
            BranchId = e.BranchId,
            BranchName = e.BranchName,
            DepartmentId = e.DepartmentId,
            DepartmentName = e.DepartmentName,
            TaxRegime = e.TaxRegime,
            FiscalYear = e.FiscalPeriod.StartDate.Year + "-" + e.FiscalPeriod.EndDate.Year,
            Status = e.Status,
            SubmittedOn = e.SubmittedOn,
            ReviewedById = e.ReviewedById,
            ReturnReason = includeDetails ? e.ReturnReason : null,
            ReviewedByName = e.ReviewedBy == null
                                 ? null
                                 : e.ReviewedBy.User.FirstName + " " + e.ReviewedBy.User.LastName,
            Items = includeDetails
                        ? e.Items.Select(i => new TaxDeclarationItemDto
                        {
                            DeletedAt = i.DeletedAt,
                            Id = i.Id,
                            SectionCategory = i.SectionCategory,
                            InvestmentType = i.InvestmentType,
                            DeclaredAmount = i.DeclaredAmount,
                            ApprovedAmount = i.ApprovedAmount,
                            ProofFileId = i.ProofFileId,
                            ProofFileName = i.ProofFile != null ? i.ProofFile.Name : null,
                            AdditionalDetails = i.AdditionalDetails
                        }).ToList()
                        : new(),
            ConcurrencyToken = e.xmin.ToString()
        };
}

internal static class TaxDeclarationResponseNames
{
    public static async Task PopulateAsync(AppDbContext db,
                                           IEnumerable<TaxDeclarationResponse> responses,
                                           CancellationToken ct)
    {
        var rows = responses.Where(r => r.ReviewedById.HasValue).ToArray();
        var ids = rows.Select(r => r.ReviewedById!.Value).Distinct().ToArray();
        var names = await db.Employees.IgnoreQueryFilters(["SoftDelete"])
                            .Where(e => ids.Contains(e.Id))
                            .Select(e => new { e.Id, Name = e.User.FirstName + " " + e.User.LastName })
                            .ToDictionaryAsync(e => e.Id, e => e.Name, ct);
        foreach (var row in rows)
            row.ReviewedByName = names.GetValueOrDefault(row.ReviewedById!.Value);
    }
}

/// <summary>An investment to declare. Its section is inferred from the investment type.</summary>
public sealed class TaxDeclarationItemInput
{
    public InvestmentType InvestmentType { get; set; }
    public decimal DeclaredAmount { get; set; }
    public Guid? ProofFileId { get; set; }
    public Dictionary<string, string> AdditionalDetails { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public class CreateMyTaxDeclarationRequest
{
    public TaxRegime TaxRegime { get; set; }
    public string FiscalYear { get; set; } = string.Empty;
    public List<TaxDeclarationItemInput> Items { get; set; } = [];
}

public class UpdateMyTaxDeclarationRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public TaxRegime TaxRegime { get; set; }
    public List<TaxDeclarationItemInput> Items { get; set; } = [];
}

public class ApproveTaxDeclarationItemOverride
{
    public Guid ItemId { get; set; }
    public decimal ApprovedAmount { get; set; }
}

public class ApproveTaxDeclarationRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public List<ApproveTaxDeclarationItemOverride> Items { get; set; } = [];
}

public class TaxDeclarationItemValidator : Validator<TaxDeclarationItemInput>
{
    public TaxDeclarationItemValidator()
    {
        RuleFor(x => x.InvestmentType).IsInEnum();
        RuleFor(x => x.DeclaredAmount).GreaterThanOrEqualTo(0);

        // Dynamic Validation against the Centralized Registry
        RuleFor(x => x).Custom((item, context) =>
        {
            var requirements = TaxDeclarationMetadataRegistry.GetRequirements(item.InvestmentType);

            foreach (var req in requirements)
            {
                item.AdditionalDetails.TryGetValue(req.Key, out var value);
                var isValueEmpty = string.IsNullOrWhiteSpace(value);

                if (req.IsRequired && isValueEmpty)
                    context.AddFailure($"AdditionalDetails[{req.Key}]", $"{req.Label} is required.");

                if (!isValueEmpty && !string.IsNullOrWhiteSpace(req.RegexPattern))
                {
                    if (!Regex.IsMatch(value!, req.RegexPattern))
                    {
                        context.AddFailure(
                            $"AdditionalDetails[{req.Key}]",
                            req.RegexError ?? $"Invalid format for {req.Label}.");
                    }
                }
            }
        });
    }
}

public class CreateMyTaxDeclarationValidator : Validator<CreateMyTaxDeclarationRequest>
{
    public CreateMyTaxDeclarationValidator()
    {
        RuleFor(x => x.TaxRegime).IsInEnum();
        RuleFor(x => x.FiscalYear).Matches(@"^(FY)?\d{2,4}-\d{2,4}$")
                                  .WithMessage("Fiscal year must be in format YYYY-YYYY, YYYY-YY, or FYXX-YY.");
        RuleForEach(x => x.Items).SetValidator(new TaxDeclarationItemValidator());
    }
}

public class UpdateMyTaxDeclarationValidator : Validator<UpdateMyTaxDeclarationRequest>
{
    public UpdateMyTaxDeclarationValidator()
    {
        RuleFor(x => x.Id).NotEmpty();
        RuleFor(x => x.IfMatch).NotEmpty();
        RuleFor(x => x.TaxRegime).IsInEnum();
        RuleForEach(x => x.Items).SetValidator(new TaxDeclarationItemValidator());
    }
}