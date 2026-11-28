using Microsoft.AspNetCore.Mvc;
using Seyal.Data;

namespace Seyal.Features.CoreHR.PreOnboarding;

public sealed class UploadCandidateDocumentRequest
{
    [FastEndpoints.FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = "";

    public Guid RequirementId { get; set; }
    public IFormFile File { get; set; } = null!;
}

public sealed class UploadCandidateDocumentEndpoint(AppDbContext db,
                                                    CandidatePortalService portal,
                                                    OnboardingStore store)
    : Endpoint<UploadCandidateDocumentRequest, CandidateDetailResponse>
{
    public override void Configure()
    {
        Post("onboarding/portal/documents");
        Group<CoreHRGroup>();
        AllowAnonymous();
        AllowFileUploads();
        Description(x => x.WithMetadata(new RequestSizeLimitAttribute(21 * 1024 * 1024)));
    }

    public override async Task HandleAsync(UploadCandidateDocumentRequest req, CancellationToken ct)
    {
        await using var tx = await store.BeginAsync(ct);
        var c = await portal.LoadAsync(HttpContext, req.IfMatch, ct);

        if (req.File == null)
            throw new ApiException(400, "A file is required.");

        var objectKey = await portal.UploadAsync(c, req.RequirementId, req.File, ct);
        portal.Audit(c, "Candidate portal: UploadCandidateDocument");

        try
        {
            store.Touch(c);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch
        {
            await portal.CleanupUploadAsync(objectKey);

            throw;
        }
        await Send.OkAsync(await store.DetailAsync(c, ct, true), ct);
    }
}