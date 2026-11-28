using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.ProfileImages;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Common.Services;

public interface IProfileImageService
{
    Task<ProfileImageResponse> UpsertImageAsync(Guid targetId,
                                                ImageType type,
                                                IFormFile file,
                                                CancellationToken ct = default);

    Task<bool> DeleteImageAsync(Guid targetId, ImageType type, CancellationToken ct = default);
    Task<bool> DeleteImageAsync(Guid targetId, ImageType type, uint expectedXmin, CancellationToken ct = default);
}

public class ProfileImageService(AppDbContext dbContext, IStorageService storageService) : IProfileImageService
{
    public async Task<ProfileImageResponse> UpsertImageAsync(Guid targetId,
                                                             ImageType type,
                                                             IFormFile file,
                                                             CancellationToken ct = default)
    {
        var image = await GetImageQuery(targetId, type).FirstOrDefaultAsync(ct);
        var oldKey = image?.ObjectKey;

        var folder = type switch
        {
            ImageType.User => "users",
            ImageType.Organization => "organizations",
            ImageType.Employee => "employees",
            ImageType.Department => "departments",
            ImageType.Designation => "designations",
            ImageType.Contact => "contacts",
            _ => "misc"
        };
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (string.IsNullOrEmpty(ext))
            ext = ".jpg";
        var key = $"public/{folder}/{targetId}/{Guid.NewGuid():N}{ext}";

        var fileKey = await storageService.UploadPublicAsync(
                          key,
                          file.OpenReadStream(),
                          file.ContentType,
                          ct);

        if (image == null)
        {
            image = new() { Type = type, ObjectKey = fileKey };
            SetForeignKey(image, targetId, type);
            dbContext.ProfileImages.Add(image);
        }
        else
            image.ObjectKey = fileKey;

        await dbContext.SaveChangesAsync(ct);

        if (!string.IsNullOrWhiteSpace(oldKey))
        {
            try
            {
                await storageService.DeletePublicAsync(oldKey, ct);
            }
            catch
            {
                /* log failure */
            }
        }

        return new()
        {
            DeletedAt = image.DeletedAt,
            Url = storageService.GetPublicUrl(fileKey)!,
            ConcurrencyToken = image.xmin.ToString()
        };
    }

    public async Task<bool> DeleteImageAsync(Guid targetId, ImageType type, CancellationToken ct = default)
        => await DeleteImageCoreAsync(targetId, type, null, ct);

    public async Task<bool> DeleteImageAsync(Guid targetId,
                                             ImageType type,
                                             uint expectedXmin,
                                             CancellationToken ct = default)
        => await DeleteImageCoreAsync(targetId, type, expectedXmin, ct);

    private async Task<bool> DeleteImageCoreAsync(Guid targetId,
                                                  ImageType type,
                                                  uint? expectedXmin,
                                                  CancellationToken ct)
    {
        var image = await GetImageQuery(targetId, type).FirstOrDefaultAsync(ct);

        if (image == null)
            return false;

        var oldKey = image.ObjectKey;
        if (expectedXmin.HasValue)
            dbContext.Entry(image).Property(i => i.xmin).OriginalValue = expectedXmin.Value;
        dbContext.ProfileImages.Remove(image);

        try
        {
            await dbContext.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            throw new ProfileImageConcurrencyException("Profile image changed before deletion.", ex);
        }

        if (!string.IsNullOrWhiteSpace(oldKey))
        {
            try
            {
                await storageService.DeletePublicAsync(oldKey, ct);
            }
            catch
            {
                /* log failure */
            }
        }

        return true;
    }

    private IQueryable<ProfileImage> GetImageQuery(Guid targetId, ImageType type)
        => type switch
        {
            ImageType.User => dbContext.ProfileImages.Where(p => p.UserId == targetId && p.Type == type),
            ImageType.Organization =>
                dbContext.ProfileImages.Where(p => p.OrganizationId == targetId && p.Type == type),
            ImageType.Employee => dbContext.ProfileImages.Where(p => p.EmployeeId == targetId && p.Type == type),
            ImageType.Department => dbContext.ProfileImages.Where(p => p.DepartmentId == targetId && p.Type == type),
            ImageType.Designation => dbContext.ProfileImages.Where(p => p.DesignationId == targetId && p.Type == type),
            ImageType.Contact => dbContext.ProfileImages.Where(p => p.ContactId == targetId && p.Type == type),
            _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
        };

    private static void SetForeignKey(ProfileImage image, Guid targetId, ImageType type)
    {
        switch (type)
        {
            case ImageType.User:
                image.UserId = targetId;

                break;
            case ImageType.Organization:
                image.OrganizationId = targetId;

                break;
            case ImageType.Employee:
                image.EmployeeId = targetId;

                break;
            case ImageType.Department:
                image.DepartmentId = targetId;

                break;
            case ImageType.Designation:
                image.DesignationId = targetId;

                break;
            case ImageType.Contact:
                image.ContactId = targetId;

                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(type), type, null);
        }
    }
}

public sealed class ProfileImageConcurrencyException(string message, Exception innerException)
    : Exception(message, innerException);