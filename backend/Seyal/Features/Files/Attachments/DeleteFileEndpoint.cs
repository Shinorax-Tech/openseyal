using Seyal.Data;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Files.Attachments;

public class DeleteFileRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class DeleteFileEndpoint(AppDbContext dbContext, ICurrentUserService currentUser)
    : Endpoint<DeleteFileRequest>
{
    public override void Configure()
    {
        Delete("attachments/{id}");
        Group<FileGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(DeleteFileRequest req, CancellationToken ct)
    {
        var file = await dbContext.Files.ScopeFiles(dbContext, currentUser, true)
                                  .Include(f => f.Employee)
                                  .FirstOrDefaultAsync(f => f.Id == req.Id, ct);

        if (file == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        dbContext.RequireVersion(file, req.IfMatch);

        var states = await FileActionAccess.LoadAsync(dbContext, currentUser, [file.Id], ct);
        var denial = FileActionAccess.DeletionDenial(
            (states.GetValueOrDefault(file.Id) ?? new FileActionState { InMutationScope = true }).WithFile(file),
            currentUser,
            HttpContext.User);

        if (denial != null)
            throw new ApiException(denial.Status, denial.Message);

        // We soft-delete the DB record. The physical S3 file remains intact until a hard-delete job purges it.
        dbContext.Files.Remove(file);

        await dbContext.SaveChangesAsync(ct);

        await Send.NoContentAsync(ct);
    }
}