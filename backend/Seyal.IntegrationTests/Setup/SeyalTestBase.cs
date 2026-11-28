using Clerk.BackendAPI;
using FastEndpoints.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Npgsql;
using Seyal.Data;
using Seyal.Domain.Common;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Domain.Services.Approvals;
using Seyal.Infrastructure.Authentication;
using StackExchange.Redis;
using Xunit;

namespace Seyal.IntegrationTests.Setup;

public abstract partial class SeyalTestBase : TestBase<SeyalAppFixture>
{
    protected SeyalTestBase(SeyalAppFixture app)
    {
        App = app;
        TestExecutionId = Guid.NewGuid().ToString();
        SeyalAppFixture.CurrentTestExecutionId.Value = TestExecutionId;

        App.SetNewStorageMock();
        SeyalAppFixture.MockDictionary[TestExecutionId] = App.StorageServiceMock;

        ClerkMock = new() { DefaultValue = DefaultValue.Mock };
        SeyalAppFixture.ClerkMockDictionary[TestExecutionId] = ClerkMock;

        WebhookVerifierMock = new();
        SeyalAppFixture.WebhookVerifierMockDictionary[TestExecutionId] = WebhookVerifierMock;

        RedisDbMock = new();
        SeyalAppFixture.RedisDbMockDictionary[TestExecutionId] = RedisDbMock;
    }

    protected SeyalAppFixture App { get; }

    public Guid DefaultOrganizationId { get; } = Guid.NewGuid();
    public Guid DefaultUserId { get; } = Guid.NewGuid();
    public Guid DefaultEmployeeId { get; } = Guid.NewGuid();
    public Guid DefaultBranchId { get; } = Guid.NewGuid();
    protected Guid DefaultApproverId { get; } = Guid.NewGuid();
    protected Guid DefaultApproverUserId { get; } = Guid.NewGuid();
    public string TestExecutionId { get; }

    public Mock<IClerkBackendApi> ClerkMock { get; }
    public Mock<IWebhookVerifier> WebhookVerifierMock { get; }
    public Mock<IDatabase> RedisDbMock { get; }

    protected virtual bool SeedDefaultBranchAndEmployee => true;

    protected virtual bool SeedApprovalConfiguration
        => GetType().Namespace is { } feature &&
           (feature.Contains("LeaveManagement") ||
            feature.Contains(".Wfh") ||
            feature.Contains(".Regularizations") ||
            feature.Contains(".Resignations") ||
            feature.Contains(".ReimbursementClaims") ||
            feature.Contains(".Approvals"));

    // --- PROPER CLIENT FACTORIES ---
    public HttpClient CreateClient(Action<HttpClient>? customizer = null)
    {
        return App.CreateClient(c =>
        {
            customizer?.Invoke(c);

            if (!c.DefaultRequestHeaders.Contains("X-Test-OrganizationId"))
                c.DefaultRequestHeaders.TryAddWithoutValidation(
                    "X-Test-OrganizationId",
                    DefaultOrganizationId.ToString());

            if (!c.DefaultRequestHeaders.Contains("X-Test-UserId"))
                c.DefaultRequestHeaders.TryAddWithoutValidation("X-Test-UserId", DefaultUserId.ToString());

            if (!c.DefaultRequestHeaders.Contains("X-Test-EmployeeId") &&
                c.DefaultRequestHeaders.GetValues("X-Test-OrganizationId").FirstOrDefault() ==
                DefaultOrganizationId.ToString())
                c.DefaultRequestHeaders.TryAddWithoutValidation("X-Test-EmployeeId", DefaultEmployeeId.ToString());

            c.DefaultRequestHeaders.TryAddWithoutValidation("X-Test-Mock-Id", TestExecutionId);
        });
    }

    public HttpClient CreateIdempotentClient(string? ifMatchToken = null)
    {
        return CreateClient(c =>
        {
            c.DefaultRequestHeaders.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString());

            if (string.IsNullOrWhiteSpace(ifMatchToken) || c.DefaultRequestHeaders.Contains("If-Match"))
                return;

            var formattedToken = ifMatchToken.StartsWith('\"') ? ifMatchToken : $"\"{ifMatchToken}\"";
            c.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", formattedToken);
        });
    }

    protected HttpClient CreateIdempotentClient(BaseEntity entity)
        => CreateIdempotentClient(entity.xmin.ToString());

    protected async Task<string> GetConcurrencyTokenAsync<TEntity>(Guid id, bool ignoreFilters = false)
        where TEntity : class
    {
        var entity = await FindEntityAsync<TEntity>(id, ignoreFilters);

        return entity is BaseEntity baseEntity
                   ? baseEntity.xmin.ToString()
                   : throw new InvalidOperationException($"{typeof(TEntity).Name} {id} was not found.");
    }

    protected override async ValueTask SetupAsync()
    {
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await ResetDatabaseAsync(db);
        var timeProvider = scope.ServiceProvider.GetRequiredService<TimeProvider>();

        var user = new User
        {
            Id = DefaultUserId, ClerkId = $"c_{DefaultUserId:N}", Email = $"test_{DefaultUserId:N}@seyal.com",
            FirstName = "Test", LastName = "User", OrganizationId = DefaultOrganizationId
        };
        var organization = new Organization
        {
            Id = DefaultOrganizationId, Name = $"Test Organization {DefaultOrganizationId:N}",
            Type = BusinessEntityType.PrivateLimited, OwnerId = DefaultUserId
        };
        await WorkspaceProvisioning.InsertOrganizationAndOwnerAsync(
            db,
            organization,
            user,
            timeProvider.GetUtcNow().UtcDateTime,
            TestContext.Current.CancellationToken);
        db.CurrentOrganizationId = DefaultOrganizationId;

        var defaultRoles = RoleSeederService.GetDefaultRolesForOrganization(DefaultOrganizationId);
        db.Roles.AddRange(defaultRoles);
        await db.SaveChangesAsync();

        if (SeedDefaultBranchAndEmployee)
        {
            var branch = new Branch
            {
                Id = DefaultBranchId,
                OrganizationId = DefaultOrganizationId,
                Name = "Default HQ Branch",
                Code = "HQ",
                IsHq = true
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();

            var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
            var employee = new Employee
            {
                Id = DefaultEmployeeId,
                UserId = DefaultUserId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                JoinedAt = today.AddYears(-10),
                DateOfBirth = today.AddYears(-25),
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = today.AddYears(-10),
                        BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(employee);
            await db.SaveChangesAsync();
        }

        var adminRole = defaultRoles.First(r => r.Name == AppRoles.Admin);
        db.UserRoles.Add(
            new() { UserId = DefaultUserId, RoleId = adminRole.Id, OrganizationId = DefaultOrganizationId });

        await db.SaveChangesAsync();
        if (SeedApprovalConfiguration)
            await EnsureApprovalReviewerAsync(db);
    }

    private static async Task ResetDatabaseAsync(AppDbContext db)
    {
        // The app fixture keeps its Quartz scheduler across individual tests.
        var tables = db.Model.GetEntityTypes()
                       .Select(entity => (Schema: entity.GetSchema() ?? "public", Name: entity.GetTableName()))
                       .Where(table => table is { Schema: "public", Name: not null } &&
                                       !table.Name.StartsWith("qrtz_", StringComparison.Ordinal))
                       .Select(table => $"\"{table.Name!.Replace("\"", "\"\"")}\"")
                       .Distinct()
                       .ToArray();

        if (tables.Length == 0)
            return;

        var sql = $"TRUNCATE TABLE {string.Join(", ", tables)} RESTART IDENTITY CASCADE";
        var ct = TestContext.Current.CancellationToken;

        // Asynchronous endpoint notifications can still be releasing database locks from the preceding test.
        for (var attempt = 0;; attempt++)
        {
            try
            {
                await db.Database.ExecuteSqlRawAsync(sql, ct);

                return;
            }
            catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.DeadlockDetected && attempt < 2) { }
        }
    }

    private async Task PrepareApprovalFixturesAsync(AppDbContext db)
    {
        var requests = new List<IApprovalRequest>();
        requests.AddRange(
            await db.LeaveRequests.Where(r => r.Status == RequestStatus.Pending && !r.ApprovalRounds.Any())
                    .ToListAsync());
        requests.AddRange(
            await db.WfhRequests.Where(r => r.Status == RequestStatus.Pending && !r.ApprovalRounds.Any())
                    .ToListAsync());
        requests.AddRange(
            await db.AttendanceRegularizationRequests
                    .Where(r => r.Status == RequestStatus.Pending && !r.ApprovalRounds.Any()).ToListAsync());
        requests.AddRange(
            await db.ReimbursementClaims.Where(r
                => r.Status == RequestStatus.Pending &&
                   !r.ApprovalRounds.Any()).ToListAsync());

        if (requests.Count == 0)
            return;

        await using var tx = db.Database.CurrentTransaction == null ? await db.Database.BeginTransactionAsync() : null;

        foreach (var request in requests)
        {
            var type = ApprovalExecutionEngine.TypeOf(request);
            ApprovalChain chain;

            try { chain = await new ApprovalChainResolver(db).ResolveAsync(request.EmployeeId, type, default); }
            catch (ApiException ex) when (ex.StatusCode == 409) { continue; }

            if (chain.Approvers.Count == 0)
                continue;

            await new ApprovalExecutionEngine(db).MaterializeAsync(request, default);

            if (request is ReimbursementClaim claim)
            {
                try { await ReimbursementReservations.ReserveAsync(db, claim, default); }
                catch (ApiException ex) when (ex.StatusCode == 409)
                {
                    /* Deliberately invalid legacy fixture. */
                }
            }

            if (request is LeaveRequest leave && leave.Type != LeaveType.Unpaid)
            {
                var balance = await db.LeaveBalances.SingleOrDefaultAsync(b
                                  => b.EmployeeId == leave.EmployeeId && b.LeaveType == leave.Type);
                if (balance != null)
                    balance.PendingDays += leave.TotalDays;
            }
        }
        await db.SaveChangesAsync();
        if (tx != null)
            await tx.CommitAsync();
    }

    private async Task EnsureApprovalReviewerAsync(AppDbContext db)
    {
        if (await db.Employees.AnyAsync(e => e.Id == DefaultApproverId))
            return;

        db.Employees.Add(
            new()
            {
                Id = DefaultApproverId,
                OrganizationId = DefaultOrganizationId,
                JoinedAt = new(2010, 1, 1),
                UserId = DefaultApproverUserId,
                User = new()
                {
                    Id = DefaultApproverUserId, OrganizationId = DefaultOrganizationId,
                    ClerkId = $"reviewer_{DefaultApproverUserId:N}",
                    Email = $"reviewer_{DefaultApproverUserId:N}@test.com",
                    FirstName = "Assigned", LastName = "Reviewer"
                },
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = new(2010, 1, 1),
                        BranchId = DefaultBranchId
                    }
                ]
            });

        foreach (var type in Enum.GetValues<ApprovalRequestType>())
        {
            db.ApprovalConfigurations.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, RequestType = type,
                    RequireSupervisors = false, RequireParentDesignation = false,
                    AdditionalApproverEmployeeIds = [DefaultApproverId]
                });
        }
        await db.SaveChangesAsync();
    }

    protected Task<string> GetApprovalStepTokenAsync(Guid requestId)
        => ExecuteDbContextAsync(db => db.RequestApprovalSteps.AsNoTracking()
                                         .Where(s => s.Round.TargetRequestId == requestId &&
                                                     s.Round.IsCurrent &&
                                                     s.ApproverEmployeeId == DefaultApproverId)
                                         .Select(s => s.xmin.ToString()).SingleAsync());

    protected async Task<HttpClient> CreateApproverClientAsync(string? ifMatchToken = null)
    {
        // Manually seeded pending requests must have the same materialized review data as API submissions.
        await ExecuteDbContextAsync(async db =>
        {
            await EnsureApprovalReviewerAsync(db);
            var requests = new List<IApprovalRequest>();
            requests.AddRange(await db.LeaveRequests.Where(r => r.Status == RequestStatus.Pending).ToListAsync());
            requests.AddRange(await db.WfhRequests.Where(r => r.Status == RequestStatus.Pending).ToListAsync());
            requests.AddRange(
                await db.AttendanceRegularizationRequests.Where(r => r.Status == RequestStatus.Pending)
                        .ToListAsync());
            requests.AddRange(
                await db.ReimbursementClaims.Where(r
                            => r.Status == RequestStatus.Pending)
                        .ToListAsync());
            requests.AddRange(
                await db.ResignationRequests.Where(r
                            => r.Status == ResignationStatus.Pending || r.Status == ResignationStatus.WithdrawalPending)
                        .ToListAsync());
            await using var tx = await db.Database.BeginTransactionAsync();

            foreach (var request in requests)
            {
                if (await db.ApprovalRounds.AnyAsync(r => r.TargetRequestId == request.Id && r.IsCurrent))
                    continue;

                await new ApprovalExecutionEngine(db).MaterializeAsync(
                    request,
                    CancellationToken.None,
                    request is ResignationRequest { Status: ResignationStatus.WithdrawalPending }
                        ? ApprovalPurpose.Withdrawal
                        : ApprovalPurpose.Submission);

                if (request is ReimbursementClaim claim)
                {
                    try { await ReimbursementReservations.ReserveAsync(db, claim, default); }
                    catch (ApiException ex) when (ex.StatusCode == 409)
                    {
                        /* Deliberately invalid legacy fixture. */
                    }
                }

                if (request is LeaveRequest leave && leave.Type != LeaveType.Unpaid)
                {
                    var balance =
                        await db.LeaveBalances.SingleOrDefaultAsync(b
                            => b.EmployeeId == leave.EmployeeId && b.LeaveType == leave.Type);
                    if (balance != null)
                        balance.PendingDays += leave.TotalDays;
                }
            }
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        });
        var actor = (Id: DefaultApproverUserId, EmployeeId: DefaultApproverId);

        return CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", actor.Id.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", actor.EmployeeId.ToString());
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());

            if (!string.IsNullOrWhiteSpace(ifMatchToken))
            {
                c.DefaultRequestHeaders.Add(
                    "If-Match",
                    ifMatchToken.StartsWith('"') ? ifMatchToken : $"\"{ifMatchToken}\"");
            }
        });
    }

    protected override ValueTask TearDownAsync()
    {
        SeyalAppFixture.MockDictionary.TryRemove(TestExecutionId, out _);
        SeyalAppFixture.ClerkMockDictionary.TryRemove(TestExecutionId, out _);
        SeyalAppFixture.WebhookVerifierMockDictionary.TryRemove(TestExecutionId, out _);
        SeyalAppFixture.RedisDbMockDictionary.TryRemove(TestExecutionId, out _);
        SeyalAppFixture.TimeProviderDictionary.TryRemove(TestExecutionId, out _);
        SeyalAppFixture.AnnouncementNotificationQueues.TryRemove(TestExecutionId, out _);

        return ValueTask.CompletedTask;
    }

    protected async Task ExecuteDbContextAsync(Func<AppDbContext, Task> action, Guid? organizationId = null)
    {
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = organizationId ?? DefaultOrganizationId;
        await action(db);
        await PrepareApprovalFixturesAsync(db);
    }

    protected async Task<T> ExecuteDbContextAsync<T>(Func<AppDbContext, Task<T>> action, Guid? organizationId = null)
    {
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = organizationId ?? DefaultOrganizationId;

        var result = await action(db);
        await PrepareApprovalFixturesAsync(db);

        return result;
    }

    protected async Task<TEntity?> FindEntityAsync<TEntity>(Guid id, bool ignoreFilters = false) where TEntity : class
    {
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = DefaultOrganizationId;

        var query = db.Set<TEntity>().AsNoTracking();
        if (typeof(TEntity) == typeof(Employee))
            query = query.Include(nameof(Employee.Assignments));
        if (ignoreFilters)
            query = query.IgnoreQueryFilters();

        return await query.FirstOrDefaultAsync(e => EF.Property<Guid>(e, "Id") == id);
    }
}