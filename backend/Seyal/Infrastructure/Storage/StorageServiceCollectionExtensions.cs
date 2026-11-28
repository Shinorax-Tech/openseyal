using Amazon.Runtime;
using Amazon.S3;

namespace Seyal.Infrastructure.Storage;

public static class StorageServiceCollectionExtensions
{
    public static IServiceCollection AddS3Storage(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddOptions<S3StorageOptions>()
                .Bind(configuration.GetSection("S3"))
                .Validate(o => !string.IsNullOrWhiteSpace(o.PublicBucketName), "S3:PublicBucketName is required.")
                .Validate(o => !string.IsNullOrWhiteSpace(o.PrivateBucketName), "S3:PrivateBucketName is required.")
                .Validate(
                    o => !string.IsNullOrWhiteSpace(o.PublicBucketName) &&
                         !string.IsNullOrWhiteSpace(o.PrivateBucketName) &&
                         !string.Equals(
                             o.PublicBucketName.Trim(),
                             o.PrivateBucketName.Trim(),
                             StringComparison.OrdinalIgnoreCase),
                    "S3 public and private buckets must be different.")
                .Validate(
                    o => Uri.TryCreate(o.PublicCdnUrl, UriKind.Absolute, out var uri) &&
                         uri.Scheme == Uri.UriSchemeHttps &&
                         !string.IsNullOrEmpty(uri.Host),
                    "S3:PublicCdnUrl must be an absolute HTTPS URL.")
                .ValidateOnStart();

        services.AddSingleton<IAmazonS3>(_ => new AmazonS3Client(
            new BasicAWSCredentials(
                configuration["S3:AccessKey"] ?? "dummy_key",
                configuration["S3:SecretKey"] ?? "dummy_secret"),
            new AmazonS3Config { ServiceURL = configuration["S3:ServiceURL"] ?? "http://localhost:9000" }));
        services.AddScoped<IStorageService, S3StorageService>();

        return services;
    }
}