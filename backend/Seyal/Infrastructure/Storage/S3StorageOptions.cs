namespace Seyal.Infrastructure.Storage;

public sealed class S3StorageOptions
{
    public string PublicBucketName { get; set; } = string.Empty;
    public string PrivateBucketName { get; set; } = string.Empty;
    public string PublicCdnUrl { get; set; } = string.Empty;
}