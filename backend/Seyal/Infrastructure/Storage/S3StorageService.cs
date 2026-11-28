using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Options;

namespace Seyal.Infrastructure.Storage;

public interface IStorageService
{
    string PublicCdnPrefix { get; }
    Task<string> UploadPublicAsync(string key, Stream fileStream, string contentType, CancellationToken ct = default);
    Task<string> UploadPrivateAsync(string key, Stream fileStream, string contentType, CancellationToken ct = default);
    Task DeletePublicAsync(string fileKey, CancellationToken ct = default);
    Task DeletePrivateAsync(string fileKey, CancellationToken ct = default);
    string GetPrivateDownloadUrl(string fileKey, TimeSpan expiresIn);
    string? GetPublicUrl(string? fileKey);
}

public class S3StorageService(IAmazonS3 s3Client, IOptions<S3StorageOptions> options) : IStorageService
{
    private readonly S3StorageOptions _options = options.Value;

    public string PublicCdnPrefix => $"{_options.PublicCdnUrl.TrimEnd('/')}/";

    public Task<string> UploadPublicAsync(string key,
                                          Stream fileStream,
                                          string contentType,
                                          CancellationToken ct = default)
        => UploadAsync(_options.PublicBucketName, key, fileStream, contentType, ct);

    public Task<string> UploadPrivateAsync(string key,
                                           Stream fileStream,
                                           string contentType,
                                           CancellationToken ct = default)
        => UploadAsync(_options.PrivateBucketName, key, fileStream, contentType, ct);

    public Task DeletePublicAsync(string fileKey, CancellationToken ct = default)
        => DeleteAsync(_options.PublicBucketName, fileKey, ct);

    public Task DeletePrivateAsync(string fileKey, CancellationToken ct = default)
        => DeleteAsync(_options.PrivateBucketName, fileKey, ct);

    public string GetPrivateDownloadUrl(string fileKey, TimeSpan expiresIn)
    {
        var request = new GetPreSignedUrlRequest
        {
            BucketName = _options.PrivateBucketName,
            Key = fileKey,
            Expires = DateTime.UtcNow.Add(expiresIn),
            Verb = HttpVerb.GET,
            Protocol = Protocol.HTTPS
        };

        return s3Client.GetPreSignedURL(request);
    }

    public string? GetPublicUrl(string? fileKey)
        => string.IsNullOrWhiteSpace(fileKey) ? null : $"{PublicCdnPrefix}{fileKey.TrimStart('/')}";

    private async Task<string> UploadAsync(string bucketName,
                                           string key,
                                           Stream fileStream,
                                           string contentType,
                                           CancellationToken ct = default)
    {
        var request = new PutObjectRequest
        {
            BucketName = bucketName,
            Key = key,
            InputStream = fileStream,
            ContentType = contentType,
            DisablePayloadSigning = true
        };

        await s3Client.PutObjectAsync(request, ct);

        return key;
    }

    private async Task DeleteAsync(string bucketName, string fileKey, CancellationToken ct = default)
    {
        var request = new DeleteObjectRequest
        {
            BucketName = bucketName,
            Key = fileKey
        };

        await s3Client.DeleteObjectAsync(request, ct);
    }
}