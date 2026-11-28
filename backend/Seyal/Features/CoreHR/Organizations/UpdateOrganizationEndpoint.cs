using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Organizations;

public class UpdateOrganizationRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public string OrganizationName { get; set; } = string.Empty;
    public string? LegalName { get; set; }
    public string? RegistrationNumber { get; set; }
    public string? EmailDomain { get; set; }
    public BusinessEntityType Type { get; set; }
    public string? IndustryType { get; set; }
    public string? GstNumber { get; set; }
    public string? PanNumber { get; set; }
    public string? Website { get; set; }
}

public class UpdateOrganizationValidator : Validator<UpdateOrganizationRequest>
{
    public UpdateOrganizationValidator()
    {
        RuleFor(x => x.OrganizationName).NotEmpty().MaximumLength(100);
        RuleFor(x => x.Type).IsInEnum();
        RuleFor(x => x.Website).MaximumLength(1024);
        RuleFor(x => x.LegalName).MaximumLength(200);
        RuleFor(x => x.RegistrationNumber).MaximumLength(100);
        RuleFor(x => x.EmailDomain).MaximumLength(255);
        RuleFor(x => x.PanNumber)
            .Matches(RegexPatterns.PanNumber).When(x => !string.IsNullOrEmpty(x.PanNumber))
            .WithMessage("Invalid PAN number format.");
    }
}

public class UpdateOrganizationEndpoint(AppDbContext dbContext,
                                        ICurrentUserService currentUser,
                                        IStorageService storageService)
    : Endpoint<UpdateOrganizationRequest, OrganizationResponse, UpdateOrganizationMapper>
{
    public override void Configure()
    {
        Patch("organizations/{id}");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.OrganizationManage, true);
    }

    public override async Task HandleAsync(UpdateOrganizationRequest req, CancellationToken ct)
    {
        if (req.Id != currentUser.OrganizationId)
        {
            await Send.ForbiddenAsync(ct);

            return;
        }

        var organization = await dbContext.Organizations
                                          .Include(c => c.ProfileImage)
                                          .FirstOrDefaultAsync(c => c.Id == req.Id, ct);

        if (organization == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(organization, req.IfMatch);

        Map.UpdateEntity(req, organization);

        await dbContext.SaveChangesAsync(ct);

        var response = Map.FromEntity(organization, storageService.GetPublicUrl(organization.ProfileImage?.ObjectKey));
        await Send.OkAsync(response, ct);
    }
}

public sealed class UpdateOrganizationMapper : Mapper<UpdateOrganizationRequest, OrganizationResponse, Organization>
{
    public override Organization UpdateEntity(UpdateOrganizationRequest r, Organization organization)
    {
        organization.Name = r.OrganizationName;
        organization.LegalName = r.LegalName;
        organization.RegistrationNumber = r.RegistrationNumber;
        organization.EmailDomain = r.EmailDomain;
        organization.Type = r.Type;
        organization.IndustryType = r.IndustryType;
        organization.GstNumber = r.GstNumber;
        organization.PanNumber = r.PanNumber;
        organization.Website = r.Website;

        return organization;
    }

    public OrganizationResponse FromEntity(Organization e, string? profileImageUrl)
        => new()

        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            Name = e.Name,
            Timezone = e.Timezone,
            LegalName = e.LegalName,
            RegistrationNumber = e.RegistrationNumber,
            EmailDomain = e.EmailDomain,
            Type = e.Type,
            Status = e.Status,
            ProfileImageUrl = profileImageUrl,
            ProfileImageConcurrencyToken = e.ProfileImage?.xmin.ToString(),
            IndustryType = e.IndustryType,
            GstNumber = e.GstNumber,
            PanNumber = e.PanNumber,
            Website = e.Website,
            OwnerId = e.OwnerId,
            ConcurrencyToken = e.xmin.ToString()
        };
}