using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class UpdateLetterTemplateEndpoint(AppDbContext db, ICurrentUserService user, OnboardingStore store)
    : Endpoint<UpdateLetterTemplateRequest, LetterTemplateResponse>
{
    public override void Configure()
    {
        Patch("onboarding/templates/{id}");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.NotificationTemplatesManage);
    }

    public override async Task HandleAsync(UpdateLetterTemplateRequest req, CancellationToken ct)
    {
        await using var tx = await store.BeginAsync(ct);
        var entity =
            await db.OnboardingTemplates.AuthorizeScope(user, AppPermissions.NotificationTemplatesManage)
                    .SingleOrDefaultAsync(x => x.Id == req.Id, ct) ??
            throw new ApiException(404, "Resource not found.");
        OnboardingStore.CheckVersion(entity, req.IfMatch);
        await store.ValidateBranchAsync(req.BranchId, AppPermissions.NotificationTemplatesManage, ct);

        if (string.IsNullOrWhiteSpace(req.Name) || req.Name.Length > 200 || !Enum.IsDefined(req.Type))
            throw new ApiException(400, "Invalid template name or type.");

        OnboardingLetterService.Validate(req.SubjectTemplate, req.BodyTemplate);

        if (req.IsDefault &&
            await db.OnboardingTemplates.AnyAsync(
                x => x.Id != entity.Id && x.BranchId == req.BranchId && x.Type == req.Type && x.IsDefault,
                ct))
        {
            throw new ApiException(
                409,
                "A default template already exists for this scope and type; clear its default first.");
        }

        entity.BranchId = req.BranchId;
        entity.Name = req.Name.Trim();
        entity.Type = req.Type;
        entity.SubjectTemplate = req.SubjectTemplate;
        entity.BodyTemplate = req.BodyTemplate;
        entity.IsDefault = req.IsDefault;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        var result = await db.OnboardingTemplates.AsNoTracking().Where(x => x.Id == entity.Id)
                             .Select(LetterTemplateResponse.Projection).SingleAsync(ct);
        await Send.OkAsync(result, ct);
    }
}