using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class UpdateDocumentRequirementEndpoint(AppDbContext db, ICurrentUserService user, OnboardingStore store)
    : Endpoint<UpdateRequirementRequest, RequirementResponse>
{
    public override void Configure()
    {
        Patch("onboarding/document-requirements/{id}");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(UpdateRequirementRequest req, CancellationToken ct)
    {
        await using var tx = await store.BeginAsync(ct);
        var entity =
            await db.BranchDocumentRequirements.AuthorizeScope(user, AppPermissions.EmployeesManage)
                    .SingleOrDefaultAsync(x => x.Id == req.Id, ct) ??
            throw new ApiException(404, "Resource not found.");
        OnboardingStore.CheckVersion(entity, req.IfMatch);
        await store.ValidateBranchAsync(req.BranchId, AppPermissions.EmployeesManage, ct);

        if (string.IsNullOrWhiteSpace(req.Name) ||
            req.Name.Length > 200 ||
            req.Description == null ||
            req.Description.Length > 2000 ||
            req.MaxFileSizeMb is < 1 or > 20 ||
            (int)req.AllowedFileTypes is < 1 or > 3)
        {
            throw new ApiException(
                400,
                "Invalid requirement name, description, format or size limit (1–20 MB).");
        }

        if (await db.BranchDocumentRequirements.AnyAsync(
                x => x.Id != entity.Id && x.BranchId == req.BranchId && x.Name == req.Name.Trim(),
                ct))
            throw new ApiException(409, "A requirement with this name already exists in this scope.");

        entity.BranchId = req.BranchId;
        entity.Name = req.Name.Trim();
        entity.Description = req.Description;
        entity.IsMandatory = req.IsMandatory;
        entity.AllowedFileTypes = req.AllowedFileTypes;
        entity.MaxFileSizeMb = req.MaxFileSizeMb;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        var result = await db.BranchDocumentRequirements.AsNoTracking().Where(x => x.Id == entity.Id)
                             .Select(RequirementResponse.Projection).SingleAsync(ct);
        await Send.OkAsync(result, ct);
    }
}