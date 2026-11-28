using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Announcements;
using Seyal.Domain.Enums;
using Seyal.Features.Announcements;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public abstract class AnnouncementTestBase(SeyalAppFixture app) : SeyalTestBase(app)
{
    protected DateTime Now => App.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime;

    protected override async ValueTask SetupAsync()
    {
        var time = new Mock<TimeProvider>();
        time.Setup(c => c.GetUtcNow()).Returns(new DateTimeOffset(2026, 10, 27, 12, 0, 0, TimeSpan.Zero));
        SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = time.Object;
        await base.SetupAsync();
    }

    protected static AnnouncementAudienceGroupInput Group(AnnouncementAudienceInput input)
    {
        if (input.AudienceGroups.Length == 0)
            input.AudienceGroups = [new()];

        return input.AudienceGroups[0];
    }

    protected CreateAnnouncementRequest Input(bool acknowledgment = false)
        => new()
        {
            Title = "Organization update", Content = "**Please read**", TargetAllEmployees = true,
            RequiresAcknowledgment = acknowledgment
        };

    protected async Task<AnnouncementResponse> CreateAsync(CreateAnnouncementRequest? input = null,
                                                           HttpClient? client = null)
    {
        var (http, response) = await (client ?? CreateIdempotentClient())
                                   .POSTAsync<CreateAnnouncementEndpoint, CreateAnnouncementRequest,
                                       AnnouncementResponse>(input ?? Input());
        http.StatusCode.ShouldBe(HttpStatusCode.Created, await http.Content.ReadAsStringAsync());
        http.Headers.ETag!.Tag.ShouldBe($"\"{response.ConcurrencyToken}\"");

        return response;
    }

    protected async Task<AnnouncementResponse> PublishAsync(AnnouncementResponse a, DateTime? scheduled = null)
    {
        var (http, response) = await CreateIdempotentClient(a.ConcurrencyToken)
                                   .POSTAsync<PublishAnnouncementEndpoint, PublishAnnouncementRequest,
                                       AnnouncementResponse>(new() { Id = a.Id, ScheduledFor = scheduled });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());

        return response;
    }

    protected HttpClient Scoped(UserPermissionScope scope, string? token = null)
    {
        var client = CreateIdempotentClient(token);
        client.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.AnnouncementsManage);
        client.DefaultRequestHeaders.Add(
            "X-Test-PermissionScopes",
            JsonSerializer.Serialize(
                new[]
                {
                    new PermissionScopeClaim(
                        AppPermissions.AnnouncementsManage,
                        scope.IsGlobal,
                        scope.AllowedBranchIds.ToArray(),
                        scope.AllowedDepartmentIds.ToArray(),
                        scope.AllowsDirectReportsOnly)
                }));

        return client;
    }

    protected async Task<Announcement> SeedAsync(AnnouncementStatus status = AnnouncementStatus.Published,
                                                 Guid? author = null,
                                                 bool all = true,
                                                 bool subordinates = false,
                                                 Guid[]? branches = null,
                                                 Guid[]? departments = null,
                                                 Guid[]? designations = null)
        => await ExecuteDbContextAsync(async db =>
        {
            var a = new Announcement
            {
                OrganizationId = DefaultOrganizationId, AuthorEmployeeId = author ?? DefaultEmployeeId,
                Title = "Seeded",
                Content = "Markdown", Status = status,
                PublishedAt = status == AnnouncementStatus.Published ? Now.AddHours(-1) : null,
                TargetAllEmployees = all,
                ScheduledFor = status == AnnouncementStatus.Scheduled ? Now.AddMinutes(-1) : null, AudienceGroups = all
                    ? []
                    :
                    [
                        new()
                        {
                            TargetSubordinatesOnly = subordinates, BranchTargets = (branches ?? []).Select(b
                                => new AnnouncementBranchTarget
                                    { OrganizationId = DefaultOrganizationId, BranchId = b }).ToList(),
                            DepartmentTargets = (departments ?? []).Select(d => new AnnouncementDepartmentTarget
                                { OrganizationId = DefaultOrganizationId, DepartmentId = d }).ToList(),
                            DesignationTargets = (designations ?? []).Select(d => new AnnouncementDesignationTarget
                                { OrganizationId = DefaultOrganizationId, DesignationId = d }).ToList()
                        }
                    ]
            };
            db.Announcements.Add(a);
            await db.SaveChangesAsync();

            return a;
        });

    protected async Task<Guid> EmployeeAsync(Guid? branch = null, Guid? department = null, Guid? designation = null)
        => await ExecuteDbContextAsync(async db =>
        {
            var e = new Employee
            {
                OrganizationId = DefaultOrganizationId,
                JoinedAt = new(2020, 1, 1),
                User = new()
                {
                    OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
                    Email = $"{Guid.NewGuid()}@example.com", FirstName = "Recipient"
                },
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = new(2020, 1, 1),
                        BranchId = branch ?? DefaultBranchId, DepartmentId = department, DesignationId = designation
                    }
                ]
            };
            db.Employees.Add(e);
            await db.SaveChangesAsync();

            return e.Id;
        });

    protected async Task<Guid> BranchAsync()
        => await ExecuteDbContextAsync(async db =>
        {
            var b = new Branch { OrganizationId = DefaultOrganizationId, Name = "Second branch", Code = "B2" };
            db.Branches.Add(b);
            await db.SaveChangesAsync();

            return b.Id;
        });

    protected async Task<Guid> DepartmentAsync(Guid? branch = null)
        => await ExecuteDbContextAsync(async db =>
        {
            var d = new Department
                { OrganizationId = DefaultOrganizationId, BranchId = branch ?? DefaultBranchId, Name = "Engineering" };
            db.Departments.Add(d);
            await db.SaveChangesAsync();

            return d.Id;
        });

    protected async Task<Guid> DesignationAsync(Guid department, string title = "Manager")
        => await ExecuteDbContextAsync(async db =>
        {
            var d = new Designation
                { OrganizationId = DefaultOrganizationId, DepartmentId = department, Title = title };
            db.Designations.Add(d);
            await db.SaveChangesAsync();

            return d.Id;
        });
}