using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moq;
using Seyal.Infrastructure.Storage;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Infrastructure.Storage;

public sealed class S3StorageServiceTests
{
    private static S3StorageService CreateStorage(IAmazonS3 client)
        => new(
            client,
            Options.Create(
                new S3StorageOptions
                {
                    PublicBucketName = "images", PrivateBucketName = "documents", PublicCdnUrl = "https://images.test/"
                }));

    [Theory, InlineData(true), InlineData(false)]
    public async Task Upload_UsesExplicitBucketAndPreservesPayload(bool isPublic)
    {
        var client = new Mock<IAmazonS3>(MockBehavior.Strict);
        using var stream = new MemoryStream([1, 2, 3]);
        var ct = TestContext.Current.CancellationToken;

        // Deliberately use a key with no visibility prefix: routing is explicit.
        const string key = "file.pdf";
        var bucket = isPublic ? "images" : "documents";
        client.Setup(s => s.PutObjectAsync(
                  It.Is<PutObjectRequest>(r =>
                      r.BucketName == bucket &&
                      r.Key == key &&
                      r.InputStream == stream &&
                      r.ContentType == "application/pdf" &&
                      r.DisablePayloadSigning == true),
                  ct))
              .ReturnsAsync(new PutObjectResponse());
        var storage = CreateStorage(client.Object);

        var result = isPublic
                         ? await storage.UploadPublicAsync(key, stream, "application/pdf", ct)
                         : await storage.UploadPrivateAsync(key, stream, "application/pdf", ct);

        result.ShouldBe(key);
        client.VerifyAll();
        client.VerifyNoOtherCalls();
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Delete_UsesExplicitBucket(bool isPublic)
    {
        var client = new Mock<IAmazonS3>(MockBehavior.Strict);
        var ct = TestContext.Current.CancellationToken;
        var bucket = isPublic ? "images" : "documents";
        client.Setup(s => s.DeleteObjectAsync(
                  It.Is<DeleteObjectRequest>(r =>
                      r.BucketName == bucket && r.Key == "file.pdf"),
                  ct))
              .ReturnsAsync(new DeleteObjectResponse());
        var storage = CreateStorage(client.Object);

        if (isPublic)
            await storage.DeletePublicAsync("file.pdf", ct);
        else
            await storage.DeletePrivateAsync("file.pdf", ct);

        client.VerifyAll();
        client.VerifyNoOtherCalls();
    }

    [Fact]
    public void Download_SignsPrivateBucketWithRequestedExpiryAndHttps()
    {
        var client = new Mock<IAmazonS3>(MockBehavior.Strict);
        var earliestExpiry = TimeProvider.System.GetUtcNow().UtcDateTime.AddMinutes(15);
        client.Setup(s => s.GetPreSignedURL(
                  It.Is<GetPreSignedUrlRequest>(r =>
                      r.BucketName == "documents" &&
                      r.Key == "private/id.pdf" &&
                      r.Verb == HttpVerb.GET &&
                      r.Protocol == Protocol.HTTPS &&
                      r.Expires >= earliestExpiry &&
                      r.Expires <= TimeProvider.System.GetUtcNow().UtcDateTime.AddMinutes(15))))
              .Returns("https://storage.test/documents/private/id.pdf?signed=true");

        CreateStorage(client.Object).GetPrivateDownloadUrl("private/id.pdf", TimeSpan.FromMinutes(15))
                                    .ShouldBe("https://storage.test/documents/private/id.pdf?signed=true");

        client.VerifyAll();
        client.VerifyNoOtherCalls();
    }

    [Theory, InlineData(null, null), InlineData("", null),
     InlineData("public/employees/image.jpg", "https://images.test/public/employees/image.jpg")]
    public void PublicUrl_UsesConfiguredCdn(string? key, string? expected)
    {
        var client = new Mock<IAmazonS3>(MockBehavior.Strict);
        CreateStorage(client.Object).GetPublicUrl(key).ShouldBe(expected);
        client.VerifyNoOtherCalls();
    }

    [Theory, InlineData(null, "documents", "https://images.test"), InlineData("images", " ", "https://images.test"),
     InlineData("images", "images", "https://images.test"), InlineData("images", "IMAGES", "https://images.test"),
     InlineData("images", "documents", null), InlineData("images", "documents", "/images"),
     InlineData("images", "documents", "http://images.test")]
    public async Task Startup_RejectsUnsafeConfiguration(string? publicBucket, string? privateBucket, string? cdn)
    {
        using var host = CreateHost(publicBucket, privateBucket, cdn);
        await Should.ThrowAsync<OptionsValidationException>(()
            => host.StartAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Startup_AcceptsSeparateBuckets()
    {
        using var host = CreateHost("images", "documents", "https://images.test");
        await host.StartAsync(TestContext.Current.CancellationToken);
        await host.StopAsync(TestContext.Current.CancellationToken);
    }

    private static IHost CreateHost(string? publicBucket, string? privateBucket, string? cdn)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.Sources.Clear();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["S3:PublicBucketName"] = publicBucket,
                ["S3:PrivateBucketName"] = privateBucket,
                ["S3:PublicCdnUrl"] = cdn,

                // Neither legacy setting may satisfy the new configuration contract.
                ["S3:BucketName"] = "legacy-shared",
                ["PublicCdnUrl"] = "https://legacy.test"
            });
        builder.Services.AddS3Storage(builder.Configuration);

        return builder.Build();
    }
}