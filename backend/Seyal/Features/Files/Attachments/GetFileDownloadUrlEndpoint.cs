using Seyal.Data;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Files.Attachments;

public class GetFileDownloadUrlRequest
{
    public Guid Id { get; set; }
}

public class GetFileDownloadUrlEndpoint(AppDbContext dbContext,
                                        ICurrentUserService currentUser,
                                        IStorageService storageService,
                                        TimeProvider timeProvider)
    : Endpoint<GetFileDownloadUrlRequest, FileDownloadUrlResponse>
{
    public override void Configure()
    {
        Get("attachments/{id}/download-url");
        Group<FileGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(GetFileDownloadUrlRequest req, CancellationToken ct)
    {
        var file = await dbContext.Files.ScopeFiles(dbContext, currentUser)
                                  .AsNoTracking()
                                  .Include(f => f.Employee)
                                  .FirstOrDefaultAsync(f => f.Id == req.Id, ct);

        if (file == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        // Generate 15-minute presigned URL
        var expiry = TimeSpan.FromMinutes(15);
        var url = storageService.GetPrivateDownloadUrl(file.ObjectKey, expiry);

        await Send.OkAsync(
            new()
            {
                Url = url,
                ExpiresAt = timeProvider.GetUtcNow().UtcDateTime.Add(expiry)
            },
            ct);
    }
}