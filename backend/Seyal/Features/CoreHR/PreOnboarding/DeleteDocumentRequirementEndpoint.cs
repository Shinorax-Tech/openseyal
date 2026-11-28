using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class DeleteDocumentRequirementEndpoint(AppDbContext db, ICurrentUserService user, OnboardingStore store)
    : Endpoint<OnboardingMutationRequest, EmptyResponse>
{
    public override void Configure()
    {
        Delete("onboarding/document-requirements/{id}");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(OnboardingMutationRequest req, CancellationToken ct)
    {
        await using var tx = await store.BeginAsync(ct);
        var entity =
            await db.BranchDocumentRequirements.AuthorizeScope(user, AppPermissions.EmployeesManage)
                    .SingleOrDefaultAsync(x => x.Id == req.Id, ct) ??
            throw new ApiException(404, "Resource not found.");
        OnboardingStore.CheckVersion(entity, req.IfMatch);
        db.BranchDocumentRequirements.Remove(entity);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await Send.NoContentAsync(ct);
    }
}