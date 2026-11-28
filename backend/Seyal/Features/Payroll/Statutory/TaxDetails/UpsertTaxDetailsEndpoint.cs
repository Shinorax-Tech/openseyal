using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Statutory;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Statutory.TaxDetails;

public class UpsertTaxDetailsEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<UpsertTaxDetailsRequest, TaxDetailsResponse, UpsertTaxDetailsMapper>
{
    public override void Configure()
    {
        Put("tax-details");
        Group<StatutoryGroup>();
        Definition.RequirePermission(AppPermissions.PayrollManage, true);
    }

    public override async Task HandleAsync(UpsertTaxDetailsRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;

        var existing = await dbContext.OrganisationTaxDetails
                                      .FirstOrDefaultAsync(d => d.OrganizationId == organizationId, ct);

        if (existing != null)
            dbContext.RequireVersion<OrganisationTaxDetail>(existing, req.IfMatch);
        else
        {
            existing = new() { OrganizationId = organizationId };
            dbContext.OrganisationTaxDetails.Add(existing);
        }

        Map.UpdateEntity(req, existing);

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(existing);

        await Send.OkAsync(response, ct);
    }
}

public sealed class UpsertTaxDetailsMapper : Mapper<UpsertTaxDetailsRequest, TaxDetailsResponse, OrganisationTaxDetail>
{
    public override OrganisationTaxDetail UpdateEntity(UpsertTaxDetailsRequest r, OrganisationTaxDetail existing)
    {
        existing.PanNumber = r.PanNumber.ToUpperInvariant();
        existing.TanNumber = r.TanNumber.ToUpperInvariant();
        existing.TdsCircle = r.TdsCircle;
        existing.TaxPaymentFrequency = r.TaxPaymentFrequency;
        existing.DeductorType = r.DeductorType;
        existing.AuthorizedPersonName = r.AuthorizedPersonName;
        existing.AuthorizedPersonFatherName = r.AuthorizedPersonFatherName;
        existing.AuthorizedPersonDesignation = r.AuthorizedPersonDesignation;

        return existing;
    }

    public override TaxDetailsResponse FromEntity(OrganisationTaxDetail existing)
        => new()
        {
            DeletedAt = existing.DeletedAt,
            Id = existing.Id,
            PanNumber = existing.PanNumber,
            TanNumber = existing.TanNumber,
            TdsCircle = existing.TdsCircle,
            TaxPaymentFrequency = existing.TaxPaymentFrequency,
            DeductorType = existing.DeductorType,
            AuthorizedPersonName = existing.AuthorizedPersonName,
            AuthorizedPersonFatherName = existing.AuthorizedPersonFatherName,
            AuthorizedPersonDesignation = existing.AuthorizedPersonDesignation,
            ConcurrencyToken = existing.xmin.ToString()
        };
}