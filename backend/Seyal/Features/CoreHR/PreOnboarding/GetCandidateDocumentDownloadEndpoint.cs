using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Features.Files.Attachments;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class GetCandidateDocumentDownloadRequest : OnboardingIdRequest
{
    public Guid DocumentId { get; set; }
}

public sealed class GetCandidateDocumentDownloadEndpoint(AppDbContext db,
                                                         OnboardingStore store,
                                                         IStorageService storage,
                                                         TimeProvider clock)
    : Endpoint<GetCandidateDocumentDownloadRequest, FileDownloadUrlResponse>
{
    public override void Configure()
    {
        Get("onboarding/candidates/{id}/documents/{documentId}/download-url");
        Group<CoreHRGroup>();
        Definition.RequirePermission(AppPermissions.EmployeesManage);
    }

    public override async Task HandleAsync(GetCandidateDocumentDownloadRequest req, CancellationToken ct)
    {
        var c = await store.LoadAsync(req.Id, null, ct);
        var doc = await db.CandidateDocuments.AsNoTracking().Include(x => x.File).SingleOrDefaultAsync(
                      x => x.Id == req.DocumentId && x.CandidateOnboardingId == c.Id,
                      ct) ??
                  throw new ApiException(404, "Document not found.");
        HttpContext.Response.Headers.CacheControl = "no-store";
        await Send.OkAsync(
            new()
            {
                Url = storage.GetPrivateDownloadUrl(doc.File.ObjectKey, TimeSpan.FromMinutes(15)),
                ExpiresAt = clock.GetUtcNow().UtcDateTime.AddMinutes(15)
            },
            ct);
    }
}