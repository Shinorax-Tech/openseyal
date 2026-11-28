using System.ClientModel;
using System.Text.Json.Serialization;
using FastEndpoints.OpenApi;
using Microsoft.AspNetCore.DataProtection;
using OpenAI;
using Resend;
using Scalar.AspNetCore;
using Seyal.Data;
using Seyal.Domain.Services;
using Seyal.Domain.Services.Approvals;
using Seyal.Domain.Services.Payroll;
using Seyal.Features.Agent.Services;
using Seyal.Features.Agent.Tools;
using Seyal.Features.Announcements;
using Seyal.Features.Approvals;
using Seyal.Features.Attendance.Productivity.Services;
using Seyal.Features.Attendance.Sessions.Services;
using Seyal.Features.Common;
using Seyal.Features.Common.Services;
using Seyal.Features.CoreHR.Employees;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.Features.Notifications.Inbox;
using Seyal.Features.Notifications.Jobs;
using Seyal.Features.Notifications.Services;
using Seyal.Features.Payroll.FbpDeclarations;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.ExceptionHandling;
using Seyal.Infrastructure.Quartz;
using Seyal.Infrastructure.Storage;
using StackExchange.Redis;
using WebPush;

GridifyGlobalConfiguration.DefaultDateTimeKind = DateTimeKind.Utc;

var provisionWorkspace = args.FirstOrDefault() == "provision";
var builder = WebApplication.CreateBuilder(provisionWorkspace ? args[1..] : args);
builder.Services.AddScoped<IAnnouncementNotificationQueue, AnnouncementNotificationQueue>();
builder.Services.AddScoped<AnnouncementAudienceService>();
builder.Services.AddScoped<AnnouncementService>();
builder.Services.AddScoped<AnnouncementRecipientQueries>();
builder.Services.AddScoped<IApprovalChainResolver, ApprovalChainResolver>();
builder.Services.AddScoped<ApprovalWorkflow>();
builder.Services.AddScoped<ApprovalDetailQueries>();

builder.Services.AddFastEndpoints().OpenApiDocument();

// Register stateless item mappers for constructor injection into endpoints.
var mapperTypes = typeof(Seyal.Program).Assembly.GetTypes()
                                       .Where(t => t is { IsClass: true, IsAbstract: false } &&
                                                   typeof(IMapper).IsAssignableFrom(t));
foreach (var type in mapperTypes)
    builder.Services.AddTransient(type);

// Database Context
builder.Services.AddDbContext<AppDbContext>(options =>
    options.UseNpgsql(
        builder.Configuration.GetConnectionString("DefaultConnection"),
        o => o.UseNetTopologySuite()));

// Redis Setup
var redisConnectionString = builder.Configuration.GetConnectionString("Redis") ?? "localhost:6379";
builder.Services.AddSingleton<IConnectionMultiplexer>(_ => ConnectionMultiplexer.Connect(redisConnectionString));
builder.Services.AddStackExchangeRedisCache(options =>
{
    options.Configuration = redisConnectionString;
    options.InstanceName = "Seyal_";
});

builder.Services.AddStackExchangeRedisOutputCache(options =>
{
    options.Configuration = redisConnectionString;
    options.InstanceName = "Seyal_Idemp_";
});
builder.Services.AddIdempotency();

// CORS
builder.Services.AddCors(options =>
{
    options.AddDefaultPolicy(policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod()
              .WithExposedHeaders("ETag");
    });
});

// Object Storage
builder.Services.AddS3Storage(builder.Configuration);
builder.Services.AddScoped<IProfileImageService, ProfileImageService>();
builder.Services.AddScoped<ITimezoneService, TimezoneService>();
builder.Services.AddScoped<IAuditLoggerService, AuditLoggerService>();
builder.Services.AddScoped<ILeaveCalculationEngine, LeaveCalculationEngine>();
builder.Services.AddScoped<ILeavePolicySyncService, LeavePolicySyncService>();
builder.Services.AddScoped<EarnedLeaveCoverageResolver>();
builder.Services.AddScoped<StatutoryEarnedLeaveGrantService>();
builder.Services.AddScoped<StatutoryEarnedLeaveReconciler>();
builder.Services.AddScoped<OshLeaveRegisterScope>();
builder.Services.AddScoped<OrganizationLeaveEncashment>();
builder.Services.AddScoped<EarnedLeaveBenefitReconciler>();
builder.Services.AddScoped<OshLeaveRolloverService>();
builder.Services.AddScoped<EarnedLeaveBenefitScheduleResolver>();
builder.Services.AddScoped<IEmployeeCodeGeneratorService, EmployeeCodeGeneratorService>();
builder.Services.AddScoped<IEmployeeAssignmentService, EmployeeAssignmentService>();
builder.Services.AddScoped<RequestDayAllocationService>();
builder.Services.AddScoped<RoleAssignmentService>();
var onboardingProtection = builder.Services.AddDataProtection().SetApplicationName("Seyal");
if (builder.Configuration["Onboarding:DataProtectionKeysPath"] is { Length: > 0 } onboardingKeysPath)
    onboardingProtection.PersistKeysToFileSystem(new(onboardingKeysPath));
builder.Services.AddScoped<OnboardingStore>();
builder.Services.AddScoped<OfferSalaryService>();
builder.Services.AddScoped<OnboardingLetterService>();
builder.Services.AddScoped<CandidatePortalAccess>();
builder.Services.AddScoped<CandidatePortalService>();
builder.Services.AddScoped<CandidateLifecycleService>();
builder.Services.AddScoped<OnboardingDispatchService>();
builder.Services.AddScoped<IOnboardingEmailQueue, OnboardingEmailQueue>();
builder.Services.AddScoped<ITimesheetEvaluationService, TimesheetEvaluationService>();
builder.Services.AddScoped<IAttendanceTimesheetSyncService, AttendanceTimesheetSyncService>();
builder.Services.AddScoped<IProductivityTelemetryService, ProductivityTelemetryService>();
builder.Services.AddScoped<ILocationTelemetryService, LocationTelemetryService>();

// Notifications
builder.Services.AddHttpClient<WebPushClient>();
builder.Services.AddScoped<INotificationResolverService, NotificationResolverService>();
builder.Services.AddScoped<IInAppNotificationService, InAppNotificationService>();
builder.Services.AddSingleton<InboxRealtime>();
builder.Services.AddScoped<InboxService>();
builder.Services.AddScoped<ITemplateRenderingService, TemplateRenderingService>();

var resendApiToken = builder.Configuration["Resend:ApiToken"] ?? Environment.GetEnvironmentVariable("RESEND_APITOKEN");
if (!string.IsNullOrWhiteSpace(resendApiToken))
    builder.Services.AddResend(o => o.ApiToken = resendApiToken);

// Messaging & Job Queues
builder.Services.AddJobQueues<SystemJobRecord, RedisJobStorageProvider>();
builder.Services.AddSeyalQuartz(builder.Configuration);

// Payroll
builder.Services.AddScoped<FbpPoolCalculator>();
builder.Services.AddScoped<IPayrollDependencyGraphBuilder, PayrollDependencyGraphBuilder>();
builder.Services.AddScoped<IExpressionEvaluatorService, ExpressionEvaluatorService>();
builder.Services.AddScoped<IStatutoryCalculationService, StatutoryCalculationService>();
builder.Services.AddScoped<ITdsProjectionService, TdsProjectionService>();
builder.Services.AddScoped<IFullAndFinalSettlementService, FullAndFinalSettlementService>();
builder.Services.AddScoped<IArrearsCalculationService, ArrearsCalculationService>();
builder.Services.AddScoped<IPayrollCalculationEngine, PayrollCalculationEngine>();
builder.Services.AddScoped<IOvertimeCalculationService, OvertimeCalculationService>();
builder.Services.AddScoped<PayrollOvertimeContextLoader>();
builder.Services.AddScoped<PayslipAllocationService>();

// Time & Webhooks
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<IWebhookVerifier, SvixWebhookVerifier>();

builder.Services.AddSeyalAuthentication(builder.Configuration);

builder.Services.AddServiceHealthChecks(
    configureChecks: hc =>
    {
        var pgConn = builder.Configuration.GetConnectionString("DefaultConnection") ??
                     throw new InvalidOperationException("Missing Postgres connection string");
        hc.AddNpgSql(pgConn, name: "postgres");

        hc.AddRedis(redisConnectionString, "redis");
    });

// Agent Services
builder.Services.AddScoped<IAgentRateLimitService, AgentRateLimitService>();
builder.Services.AddScoped<IAiConfigurationService, AiConfigurationService>();
builder.Services.AddScoped<IAgentOrchestratorService, AgentOrchestratorService>();
builder.Services.AddScoped<IAgentStreamIdempotencyService, AgentStreamIdempotencyService>();
builder.Services.AddSingleton<IAgentChatClientFactory, OpenAiAgentChatClientFactory>();
builder.Services.Configure<AgentOrchestratorOptions>(builder.Configuration.GetSection("AI:Agent"));
builder.Services.Configure<AgentRateLimitOptions>(builder.Configuration.GetSection("AI:RateLimits"));

// Agent Tools
var agentToolTypes = typeof(Seyal.Program).Assembly.GetTypes()
                                          .Where(t => t is { IsClass: true, IsAbstract: false } &&
                                                      typeof(IAgentTool).IsAssignableFrom(t));
foreach (var type in agentToolTypes)
    builder.Services.AddScoped(typeof(IAgentTool), type);

// OpenAI Configuration
builder.Services.AddSingleton<OpenAIClient>(sp =>
{
    var config = sp.GetRequiredService<IConfiguration>();
    var apiKey = config["AI:ApiKey"] ?? "dummy_key";
    var baseUrl = config["AI:BaseUrl"];

    var options = new OpenAIClientOptions();
    if (!string.IsNullOrWhiteSpace(baseUrl))
        options.Endpoint = new(baseUrl);

    return new(new ApiKeyCredential(apiKey), options);
});

var app = builder.Build();

using (var scope = app.Services.CreateScope())
{
    var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
    var logger = scope.ServiceProvider.GetRequiredService<ILogger<Seyal.Program>>();

    logger.LogInformation("Applying database migrations.");
    await dbContext.Database.MigrateAsync();
    logger.LogInformation("Database migrations applied.");

    if (provisionWorkspace)
    {
        var organizationId = await WorkspaceProvisioning.RunAsync(
                                 scope.ServiceProvider,
                                 app.Configuration,
                                 app.Lifetime.ApplicationStopping);
        logger.LogInformation("Workspace {OrganizationId} provisioned.", organizationId);

        return;
    }

    EmployeeHistoryRegistry.Initialize(dbContext);
}

app.MapGet(
    "/health/ready",
    async (AppDbContext db, CancellationToken ct) =>
        await db.Organizations.AnyAsync(ct)
            ? Results.Ok()
            : Results.StatusCode(StatusCodes.Status503ServiceUnavailable)).AllowAnonymous();

app.UseCors();
app.UseDefaultFiles();
app.UseStaticFiles();
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api/v1/onboarding"))
    {
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers["Referrer-Policy"] = "no-referrer";
    }
    await next(context);
});
app.UseAuthentication();
app.UseMiddleware<CandidatePortalMiddleware>();
app.UseAuthorization();
app.UseSeyalExceptionHandling();

app.UseOutputCache();

app.UseJobQueues(o =>
{
    o.MaxConcurrency = 4;
    o.ExecutionTimeLimit = TimeSpan.FromMinutes(2);
});

app.UseFastEndpoints(c =>
{
    c.Endpoints.RoutePrefix = "api/v1";
    c.Binding.UsePropertyNamingPolicy = true;
    c.Errors.UseProblemDetails(options =>
        options.DetailTransformer = problem => string.Join("; ", problem.Errors.Select(error => error.Reason)));
    c.Errors.ContentType = "application/problem+json";

    // c.Serializer.Options.AddSerializerContextsFromSeyal();

    // Enum string serialization
    c.Serializer.Options.Converters.Add(new JsonStringEnumConverter());
    c.Serializer.Options.DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull;

    c.Serializer.ResponseSerializer = (response, dto, contentType, jsonContext, ct) =>
    {
        ResourceEtagHeaders.Apply(response, dto);
        var responseType = dto?.GetType() ?? typeof(object);

        return jsonContext is null
                   ? response.WriteAsJsonAsync(dto, responseType, c.Serializer.Options, contentType, ct)
                   : response.WriteAsJsonAsync(dto, responseType, jsonContext, contentType, ct);
    };

    // IDEMPOTENCY
    c.Endpoints.Configurator = ep =>
    {
        var isMutation = ep.Verbs.Contains("POST") ||
                         ep.Verbs.Contains("PUT") ||
                         ep.Verbs.Contains("PATCH") ||
                         ep.Verbs.Contains("DELETE");

        var isWebhook = ep.Routes.Any(r => r.Contains("webhooks", StringComparison.OrdinalIgnoreCase));

        var isSseStream = ep.Routes.Any(r => r.Contains("messages", StringComparison.OrdinalIgnoreCase));

        if (isMutation && !isWebhook && !isSseStream)
        {
            ep.Idempotency(o =>
            {
                o.HeaderName = "Idempotency-Key";
                o.CacheDuration = TimeSpan.FromHours(24);
                o.IgnoreRequestBody = true;
                o.AdditionalHeaders =
                [
                    .. o.AdditionalHeaders, "X-Candidate-Cache-Scope"
                ];
            });
        }
    };
});

app.MapFallbackToFile("index.html");

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapOpenApi("/openapi/{documentName}.yaml");
    app.MapScalarApiReference(o =>
    {
        o.AddDocuments("v1");
        o.OperationTitleSource = OperationTitleSource.Path;
    });
}

app.Run();

namespace Seyal
{
    public class Program { }
}