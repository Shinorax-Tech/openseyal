using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using Fluid;
using Fluid.Values;
using Seyal.Data;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Features.Common;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class OnboardingLetterService(AppDbContext db)
{
    public static readonly string[] Placeholders =
    [
        "Candidate.Name", "Candidate.FirstName", "Candidate.Email", "Offer.AnnualCtc", "Offer.MonthlyGross",
        "Offer.JoiningDate", "Offer.RoleTitle", "Offer.Department", "Offer.Branch", "Organization.Name",
        "Organization.Address",
        "MagicPortalUrl", "SalaryTable"
    ];

    public static void Validate(string subject, string body)
    {
        if (string.IsNullOrWhiteSpace(subject) ||
            subject.Length > 1000 ||
            string.IsNullOrWhiteSpace(body) ||
            body.Length > 100000 ||
            !FluidTemplateValidator.IsValid(subject) ||
            !FluidTemplateValidator.IsValid(body))
        {
            throw new ApiException(
                400,
                "Provide valid subject (up to 1,000 characters) and body (up to 100,000 characters).");
        }
    }

    public async Task<OnboardingTemplate> ResolveAsync(CandidateOnboarding c,
                                                       OnboardingTemplateType type,
                                                       Guid? selected,
                                                       CancellationToken ct)
    {
        var query = db.OnboardingTemplates.AsNoTracking()
                      .Where(x => x.Type == type && (x.BranchId == c.BranchId || x.BranchId == null));
        var template = selected.HasValue
                           ? await query.SingleOrDefaultAsync(x => x.Id == selected, ct)
                           : await query.Where(x => x.IsDefault).OrderByDescending(x => x.BranchId.HasValue)
                                        .FirstOrDefaultAsync(ct);

        return template ??
               throw new ApiException(400, "Select an available letter template or configure a default.");
    }

    public async Task<LetterPreviewResponse> RenderAsync(CandidateOnboarding c,
                                                         OnboardingTemplate template,
                                                         string portalUrl,
                                                         CancellationToken ct)
    {
        var organization = await db.Organizations.AsNoTracking().Where(x => x.Id == c.OrganizationId)
                                   .Select(x => new { x.Name, x.Address }).SingleAsync(ct);
        var branch =
            await db.Branches.AsNoTracking().Where(x => x.Id == c.BranchId).Select(x => x.Name).SingleAsync(ct);
        var department = await db.Departments.AsNoTracking().Where(x => x.Id == c.DepartmentId).Select(x => x.Name)
                                 .SingleAsync(ct);
        var role = await db.Designations.AsNoTracking().Where(x => x.Id == c.DesignationId).Select(x => x.Title)
                           .SingleAsync(ct);
        var address = organization.Address;
        var payload = new Dictionary<string, object>
        {
            ["Candidate"] = new Dictionary<string, object>
                { ["Name"] = c.FirstName + " " + c.LastName, ["FirstName"] = c.FirstName, ["Email"] = c.Email },
            ["Offer"] = new Dictionary<string, object>
            {
                ["AnnualCtc"] = c.OfferedAnnualCtc,
                ["MonthlyGross"] = (object?)c.SalaryBreakdown.MonthlyGross ?? string.Empty,
                ["JoiningDate"] = c.ProposedJoiningDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
                ["RoleTitle"] = role,
                ["Department"] = department, ["Branch"] = branch
            },
            ["Organization"] = new Dictionary<string, object>
            {
                ["Name"] = organization.Name,
                ["Address"] = address == null
                                  ? ""
                                  : string.Join(
                                      ", ",
                                      address.AddressLine,
                                      address.City,
                                      address.State,
                                      address.Zip,
                                      address.Country)
            },
            ["MagicPortalUrl"] = portalUrl
        };

        return await RenderSourceAsync(template.SubjectTemplate, template.BodyTemplate, payload, c.SalaryBreakdown, ct);
    }

    public static async Task<LetterPreviewResponse> RenderSourceAsync(string subject,
                                                                      string body,
                                                                      Dictionary<string, object> payload,
                                                                      OfferSalarySnapshot salary,
                                                                      CancellationToken ct)
    {
        Validate(subject, body);
        var context = new TemplateContext(
            payload,
            new TemplateOptionsBuilder().WithMaxSteps(10000).WithMaxRecursion(50).Build());
        context.SetValue("SalaryTable", StringValue.Create(SalaryTable(salary), false));

        try
        {
            var parser = new FluidParser();
            parser.TryParse(subject, out var s, out _);
            parser.TryParse(body, out var b, out _);
            ct.ThrowIfCancellationRequested();
            var renderedSubject = await s.RenderAsync(context);
            var renderedBody = await b.RenderAsync(context, HtmlEncoder.Default);

            if (renderedSubject.Length > 200 ||
                renderedBody.Length > 100000 ||
                renderedSubject.Contains('\r') ||
                renderedSubject.Contains('\n'))
            {
                throw new ApiException(
                    400,
                    "Rendered letter exceeds output limits or contains an invalid subject.");
            }

            return new(renderedSubject, renderedBody);
        }
        catch (Exception e) when (e is FluidException or InvalidOperationException or ArgumentException)
        {
            throw new ApiException(400, "Letter rendering failed; simplify the template expressions.");
        }
    }

    public static string SalaryTable(OfferSalarySnapshot salary)
    {
        var html = new StringBuilder(
            "<table style=\"border-collapse:collapse;width:100%\"><thead><tr><th>Component</th><th>Type</th><th>Monthly</th><th>Annual</th></tr></thead><tbody>");

        foreach (var line in salary.Lines)
        {
            html.Append("<tr><td>").Append(HtmlEncoder.Default.Encode(line.Name)).Append("</td><td>")
                .Append(HtmlEncoder.Default.Encode(line.Category)).Append("</td><td>")
                .Append(line.Monthly.ToString("N2", CultureInfo.InvariantCulture)).Append("</td><td>")
                .Append(line.Annual.ToString("N2", CultureInfo.InvariantCulture)).Append("</td></tr>");
        }

        return html.Append("<tr><th>Annual CTC</th><td></td><td></td><td>")
                   .Append(salary.AnnualCtc.ToString("N2", CultureInfo.InvariantCulture))
                   .Append(
                       "</td></tr></tbody></table><p>Deductions are estimates; actual payroll depends on applicable employee inputs.</p>")
                   .ToString();
    }
}