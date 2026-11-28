using Seyal.Data;
using Seyal.Features.Files.Attachments;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class GetPortalDocumentDownloadRequest : OnboardingIdRequest
{
    public Guid DocumentId { get; set; }
}

public sealed class GetPortalDocumentDownloadEndpoint(AppDbContext db,
                                                      CandidatePortalService portal,
                                                      IStorageService storage,
                                                      TimeProvider clock)
    : Endpoint<GetPortalDocumentDownloadRequest, FileDownloadUrlResponse>
{
    public override void Configure()
    {
        Get("onboarding/portal/documents/{documentId}/download-url");
        Group<CoreHRGroup>();
        AllowAnonymous();
    }

    public override async Task HandleAsync(GetPortalDocumentDownloadRequest req, CancellationToken ct)
    {
        var c = await portal.LoadAsync(HttpContext, null, ct);
        var doc = await db.CandidateDocuments.AsNoTracking().Include(x => x.File).SingleOrDefaultAsync(
                      x => x.Id == req.DocumentId && x.CandidateOnboardingId == c.Id && x.IsCurrent,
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