using Seyal.Data;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;

namespace Seyal.Features.Files.Attachments;

public static class BranchDocumentRules
{
    public static async Task<List<BranchDocumentRequirement>> ResolveAsync(AppDbContext db,
                                                                           Guid? branchId,
                                                                           CancellationToken ct)
    {
        var custom = branchId.HasValue && await db.BranchDocumentRequirements.AnyAsync(x => x.BranchId == branchId, ct);

        return await db.BranchDocumentRequirements.AsNoTracking()
                       .Where(x => custom ? x.BranchId == branchId : x.BranchId == null).OrderBy(x => x.Name)
                       .ToListAsync(ct);
    }

    public static async Task<FileType> ValidateFileAsync(IFormFile file,
                                                         BranchDocumentRequirement requirement,
                                                         CancellationToken ct)
    {
        if (file.Length <= 0 || file.Length > requirement.MaxFileSizeMb * 1024L * 1024 || file.FileName.Length > 512)
            throw new ApiException(400, "The file is empty, too large, or has an invalid name.");

        await using var stream = file.OpenReadStream();
        var bytes = new byte[12];
        var read = await stream.ReadAtLeastAsync(bytes, 12, false, ct);
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        var content = file.ContentType.ToLowerInvariant();
        var pdf = read >= 5 &&
                  bytes.AsSpan(0, 5).SequenceEqual("%PDF-"u8) &&
                  ext == ".pdf" &&
                  content == "application/pdf";
        var image = (read >= 8 &&
                     bytes.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) &&
                     ext == ".png" &&
                     content == "image/png") ||
                    (read >= 3 &&
                     bytes[0] == 255 &&
                     bytes[1] == 216 &&
                     bytes[2] == 255 &&
                     ext is ".jpg" or ".jpeg" &&
                     content == "image/jpeg") ||
                    (read >= 6 &&
                     (bytes.AsSpan(0, 6).SequenceEqual("GIF87a"u8) || bytes.AsSpan(0, 6).SequenceEqual("GIF89a"u8)) &&
                     ext == ".gif" &&
                     content == "image/gif") ||
                    (read >= 12 &&
                     bytes.AsSpan(0, 4).SequenceEqual("RIFF"u8) &&
                     bytes.AsSpan(8, 4).SequenceEqual("WEBP"u8) &&
                     ext == ".webp" &&
                     content == "image/webp");

        if (pdf && requirement.AllowedFileTypes.HasFlag(CandidateFileFormats.Pdf))
            return FileType.Pdf;
        if (image && requirement.AllowedFileTypes.HasFlag(CandidateFileFormats.Image))
            return FileType.Image;

        throw new ApiException(
            400,
            "File content, extension and MIME type must agree. Supported: PDF, JPEG, PNG, GIF and WebP, subject to requirement formats.");
    }
}