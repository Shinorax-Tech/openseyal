using System.Collections.Concurrent;
using Clerk.BackendAPI;
using FastEndpoints.Testing;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Moq;
using Seyal.Data;
using Seyal.Features.Announcements;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;
using StackExchange.Redis;
using Testcontainers.PostgreSql;

namespace Seyal.IntegrationTests.Setup;

public class SeyalAppFixture : AppFixture<Program>
{
    private static readonly AsyncLocal<Mock<IStorageService>?> _localStorageMock = new();

    private static readonly PostgreSqlContainer _dbContainer = new PostgreSqlBuilder("postgis/postgis:latest")
                                                               .WithDatabase("seyal_test_db")
                                                               .WithUsername("postgres")
                                                               .WithPassword("password123")
                                                               .Build();

    private static readonly Task _dbStartTask = _dbContainer.StartAsync();

    private static readonly SemaphoreSlim _dbInitSemaphore = new(1, 1);
    private static bool _dbInitialized;
    public static readonly AsyncLocal<string?> CurrentTestExecutionId = new();

    public static string DatabaseConnectionString => _dbContainer.GetConnectionString();

    public static ConcurrentDictionary<string, IAnnouncementNotificationQueue> AnnouncementNotificationQueues { get; } =
        new();

    public static ConcurrentDictionary<string, IOnboardingEmailQueue> OnboardingEmailQueues { get; } = new();

    public static ConcurrentDictionary<string, Mock<IStorageService>> MockDictionary { get; } = new();
    public static ConcurrentDictionary<string, Mock<IClerkBackendApi>> ClerkMockDictionary { get; } = new();
    public static ConcurrentDictionary<string, Mock<IWebhookVerifier>> WebhookVerifierMockDictionary { get; } = new();
    public static ConcurrentDictionary<string, Mock<IDatabase>> RedisDbMockDictionary { get; } = new();

    public static ConcurrentDictionary<RedisChannel, byte> FailNextInboxSubscription { get; } = new();

    public static ConcurrentDictionary<string, TimeProvider> TimeProviderDictionary { get; } = new();

    public Mock<IClerkBackendApi> ClerkMock { get; } = new() { DefaultValue = DefaultValue.Mock };
    public Mock<IWebhookVerifier> WebhookVerifierMock { get; } = new();

    public Mock<IStorageService> StorageServiceMock
    {
        get
        {
            var mock = _localStorageMock.Value;

            if (mock == null)
            {
                mock = new();
                _localStorageMock.Value = mock;
            }

            return mock;
        }
    }

    public void SetNewStorageMock()
    {
        _localStorageMock.Value = new();
    }

    public void ClearStorageMock()
    {
        _localStorageMock.Value = null;
    }

    protected override async ValueTask PreSetupAsync()
    {
        await _dbStartTask;
        Environment.SetEnvironmentVariable("ConnectionStrings__DefaultConnection", _dbContainer.GetConnectionString());
        Environment.SetEnvironmentVariable("ConnectionStrings__Redis", "localhost:6379");

        if (!_dbInitialized)
        {
            var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
            optionsBuilder.UseNpgsql(_dbContainer.GetConnectionString(), o => o.UseNetTopologySuite());
            using var db = new AppDbContext(optionsBuilder.Options);
            await db.Database.MigrateAsync();

            _dbInitialized = true;
        }
    }

    protected override void ConfigureApp(IWebHostBuilder builder)
    {
        Environment.SetEnvironmentVariable("Clerk__WebhookSecret", "whsec_test_secret");
        builder.UseSetting("Clerk:WebhookSecret", "whsec_test_secret");

        builder.UseSetting("Onboarding:PortalUrl", "https://candidate.test/onboarding");
        builder.UseSetting("S3:PublicBucketName", "seyal-public-test");
        builder.UseSetting("S3:PrivateBucketName", "seyal-private-test");
        builder.UseSetting("S3:PublicCdnUrl", "https://images.test");

        Environment.SetEnvironmentVariable("WebPush__PublicKey", "test_public_key");
        builder.UseSetting("WebPush:PublicKey", "test_public_key");
    }

    protected override void ConfigureServices(IServiceCollection services)
    {
        // Find and remove the Quartz background worker so it doesn't hang xUnit
        var quartzHostedService = services.FirstOrDefault(d =>
            d.ServiceType == typeof(IHostedService) &&
            d.ImplementationType?.FullName?.Contains("QuartzHostedService") == true);

        if (quartzHostedService != null)
            services.Remove(quartzHostedService);
        services.RemoveAll(typeof(DbContextOptions<AppDbContext>));
        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(_dbContainer.GetConnectionString(), o => o.UseNetTopologySuite()));

        services.Configure<AuthenticationOptions>(options =>
        {
            options.DefaultAuthenticateScheme = "Test";
            options.DefaultChallengeScheme = "Test";
        });
        services.AddAuthentication("Test")
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("Test", _ => { });

        services.RemoveAll(typeof(IClerkBackendApi));
        services.AddTransient<IClerkBackendApi>(sp =>
        {
            var httpContextAccessor = sp.GetRequiredService<IHttpContextAccessor>();
            var context = httpContextAccessor.HttpContext;
            string? mockId = null;
            if (context != null && context.Request.Headers.TryGetValue("X-Test-Mock-Id", out var mockIdValues))
                mockId = mockIdValues.ToString();
            else
                mockId = CurrentTestExecutionId.Value;

            if (mockId != null && ClerkMockDictionary.TryGetValue(mockId, out var registeredMock))
                return registeredMock.Object;

            return ClerkMock.Object;
        });

        services.RemoveAll(typeof(IWebhookVerifier));
        services.AddTransient<IWebhookVerifier>(sp =>
        {
            var httpContextAccessor = sp.GetRequiredService<IHttpContextAccessor>();
            var context = httpContextAccessor.HttpContext;
            string? mockId = null;
            if (context != null && context.Request.Headers.TryGetValue("X-Test-Mock-Id", out var mockIdValues))
                mockId = mockIdValues.ToString();
            else
                mockId = CurrentTestExecutionId.Value;

            if (mockId != null && WebhookVerifierMockDictionary.TryGetValue(mockId, out var registeredMock))
                return registeredMock.Object;

            return WebhookVerifierMock.Object;
        });

        services.RemoveAll(typeof(IStorageService));
        services.AddSingleton<IStorageService>(sp =>
            new DelegatingStorageService(this, sp.GetRequiredService<IHttpContextAccessor>()));

        services.RemoveAll(typeof(IConnectionMultiplexer));
        var redisMock = new Mock<IConnectionMultiplexer>();
        var subscriber = new Mock<ISubscriber>();
        var subscriptions =
            new ConcurrentDictionary<(RedisChannel Channel, Action<RedisChannel, RedisValue> Handler), byte>();
        redisMock.Setup(r => r.GetSubscriber(It.IsAny<object>())).Returns(subscriber.Object);
        subscriber.Setup(s => s.SubscribeAsync(
                      It.IsAny<RedisChannel>(),
                      It.IsAny<Action<RedisChannel, RedisValue>>(),
                      It.IsAny<CommandFlags>()))
                  .Returns((RedisChannel channel, Action<RedisChannel, RedisValue> handler, CommandFlags _) =>
                  {
                      subscriptions.TryAdd((channel, handler), 0);

                      return FailNextInboxSubscription.TryRemove(channel, out var _)
                                 ? Task.FromException(
                                     new RedisConnectionException(ConnectionFailureType.UnableToConnect, "Test outage"))
                                 : Task.CompletedTask;
                  });
        subscriber.Setup(s => s.IsConnected(It.IsAny<RedisChannel>())).Returns(true);
        subscriber.Setup(s => s.UnsubscribeAsync(
                      It.IsAny<RedisChannel>(),
                      It.IsAny<Action<RedisChannel, RedisValue>>(),
                      It.IsAny<CommandFlags>()))
                  .Callback<RedisChannel, Action<RedisChannel, RedisValue>, CommandFlags>((channel, handler, _) =>
                      subscriptions.TryRemove((channel, handler), out var _))
                  .Returns(Task.CompletedTask);
        subscriber
            .Setup(s => s.PublishAsync(It.IsAny<RedisChannel>(), It.IsAny<RedisValue>(), It.IsAny<CommandFlags>()))
            .Returns((RedisChannel channel, RedisValue message, CommandFlags _) =>
            {
                var listeners = subscriptions.Keys.Where(s => s.Channel == channel).ToArray();
                foreach (var listener in listeners)
                    listener.Handler(channel, message);

                return Task.FromResult((long)listeners.Length);
            });
        services.AddSingleton<IConnectionMultiplexer>(sp =>
        {
            var httpContextAccessor = sp.GetRequiredService<IHttpContextAccessor>();
            redisMock.Setup(r => r.GetDatabase(It.IsAny<int>(), It.IsAny<object>())).Returns(() =>
            {
                var context = httpContextAccessor.HttpContext;
                string? mockId = null;
                if (context != null && context.Request.Headers.TryGetValue("X-Test-Mock-Id", out var mockIdValues))
                    mockId = mockIdValues.ToString();
                else
                    mockId = CurrentTestExecutionId.Value;

                if (mockId != null && RedisDbMockDictionary.TryGetValue(mockId, out var dbMock))
                    return dbMock.Object;

                return new Mock<IDatabase>().Object;
            });

            return redisMock.Object;
        });

        services.RemoveAll<IOnboardingEmailQueue>();
        services.AddScoped<IOnboardingEmailQueue>(sp =>
        {
            var accessor = sp.GetRequiredService<IHttpContextAccessor>();
            var key = accessor.HttpContext?.Request.Headers["X-Test-Mock-Id"].FirstOrDefault() ??
                      CurrentTestExecutionId.Value;

            return key != null && OnboardingEmailQueues.TryGetValue(key, out var queue)
                       ? queue
                       : Mock.Of<IOnboardingEmailQueue>();
        });
        services.RemoveAll(typeof(IAnnouncementNotificationQueue));
        services.AddScoped<IAnnouncementNotificationQueue>(sp =>
        {
            var accessor = sp.GetService<IHttpContextAccessor>();
            var mockId = accessor?.HttpContext?.Request.Headers["X-Test-Mock-Id"].FirstOrDefault() ??
                         CurrentTestExecutionId.Value;

            return mockId != null && AnnouncementNotificationQueues.TryGetValue(mockId, out var queue)
                       ? queue
                       : Mock.Of<IAnnouncementNotificationQueue>();
        });

        services.RemoveAll(typeof(IDistributedCache));
        services.AddDistributedMemoryCache();

        services.RemoveAll(typeof(IOutputCacheStore));
        services.AddOutputCache();

        services.RemoveAll(typeof(TimeProvider));
        services.AddTransient<TimeProvider>(sp =>
        {
            var httpContextAccessor = sp.GetRequiredService<IHttpContextAccessor>();
            var context = httpContextAccessor.HttpContext;
            string? mockId = null;
            if (context != null && context.Request.Headers.TryGetValue("X-Test-Mock-Id", out var mockIdValues))
                mockId = mockIdValues.ToString();
            else
                mockId = CurrentTestExecutionId.Value;

            if (mockId != null && TimeProviderDictionary.TryGetValue(mockId, out var provider))
                return provider;

            return TimeProvider.System;
        });
    }

    protected override async ValueTask SetupAsync()
    {
        await _dbInitSemaphore.WaitAsync();

        try
        {
            // Migrations are now handled in PreSetupAsync before the host starts.
        }
        finally
        {
            _dbInitSemaphore.Release();
        }
    }

    protected override ValueTask TearDownAsync()
        => ValueTask.CompletedTask;
}

public class DelegatingStorageService(SeyalAppFixture fixture, IHttpContextAccessor httpContextAccessor)
    : IStorageService
{
    private const string DefaultCdnPrefix = "https://pub-39d2eff190c94391bafd4d5e7cb1a51b.r2.dev/";

    public string PublicCdnPrefix
    {
        get
        {
            var prefix = GetMock().Object.PublicCdnPrefix;

            return string.IsNullOrEmpty(prefix) ? DefaultCdnPrefix : prefix;
        }
    }

    public Task<string> UploadPublicAsync(string key,
                                          Stream fileStream,
                                          string contentType,
                                          CancellationToken ct = default)
        => GetMock().Object.UploadPublicAsync(key, fileStream, contentType, ct);

    public Task<string> UploadPrivateAsync(string key,
                                           Stream fileStream,
                                           string contentType,
                                           CancellationToken ct = default)
        => GetMock().Object.UploadPrivateAsync(key, fileStream, contentType, ct);

    public Task DeletePublicAsync(string fileKey, CancellationToken ct = default)
        => GetMock().Object.DeletePublicAsync(fileKey, ct);

    public Task DeletePrivateAsync(string fileKey, CancellationToken ct = default)
        => GetMock().Object.DeletePrivateAsync(fileKey, ct);

    public string GetPrivateDownloadUrl(string fileKey, TimeSpan expiresIn)
        => GetMock().Object.GetPrivateDownloadUrl(fileKey, expiresIn);

    public string? GetPublicUrl(string? fileKey)
    {
        if (string.IsNullOrWhiteSpace(fileKey))
            return null;

        var fromMock = GetMock().Object.GetPublicUrl(fileKey);

        if (!string.IsNullOrEmpty(fromMock))
            return fromMock;

        return $"{PublicCdnPrefix.TrimEnd('/')}/{fileKey.TrimStart('/')}";
    }

    private Mock<IStorageService> GetMock()
    {
        var context = httpContextAccessor.HttpContext;

        if (context != null && context.Request.Headers.TryGetValue("X-Test-Mock-Id", out var mockIdValues))
        {
            var mockId = mockIdValues.ToString();

            if (SeyalAppFixture.MockDictionary.TryGetValue(mockId, out var registeredMock))
                return registeredMock;
        }

        return fixture.StorageServiceMock;
    }
}