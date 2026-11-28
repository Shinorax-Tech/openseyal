using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class DeleteLetterTemplateEndpoint(AppDbContext db, ICurrentUserService user, OnboardingStore store)
    : Endpoint<OnboardingMutationRequest, EmptyResponse>
{
    public override void Configure()
    {
        Delete("onboarding/templates/{id}");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.NotificationTemplatesManage);
    }

    public override async Task HandleAsync(OnboardingMutationRequest req, CancellationToken ct)
    {
        await using var tx = await store.BeginAsync(ct);
        var entity =
            await db.OnboardingTemplates.AuthorizeScope(user, AppPermissions.NotificationTemplatesManage)
                    .SingleOrDefaultAsync(x => x.Id == req.Id, ct) ??
            throw new ApiException(404, "Resource not found.");
        OnboardingStore.CheckVersion(entity, req.IfMatch);
        db.OnboardingTemplates.Remove(entity);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await Send.NoContentAsync(ct);
    }
}