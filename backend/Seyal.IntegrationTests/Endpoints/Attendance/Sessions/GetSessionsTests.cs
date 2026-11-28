using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Sessions;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Sessions;

public class GetSessionsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task SessionCapabilities_MatchDirectReportEditDeleteAndRestore(bool manager)
    {
        AttendanceSession active = null!,
                          archived = null!,
                          other = null!;
        var start = new DateTime(2026, 2, 18, 9, 0, 0, DateTimeKind.Utc);
        await ExecuteDbContextAsync(async db =>
        {
            var people = await ScopedRecordTestData.SeedAsync(db, DefaultOrganizationId, DefaultEmployeeId);
            active = new()
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = people.Report.Id,
                Date = DateOnly.FromDateTime(start),
                CheckIn = start, CheckOut = start.AddHours(1)
            };
            archived = new()
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = people.Report.Id,
                Date = DateOnly.FromDateTime(start.AddDays(1)), CheckIn = start.AddDays(1),
                CheckOut = start.AddDays(1).AddHours(1), DeletedAt = DateTime.UtcNow
            };
            other = new()
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = people.Other.Id, Date = active.Date,
                CheckIn = start,
                CheckOut = start.AddHours(1)
            };
            await db.AttendanceSessions.AddRangeAsync(active, archived, other);
            await db.SaveChangesAsync();
        });
        var client = CreateClient(c => ScopedRecordTestData.Configure(
            c,
            AppPermissions.AttendanceRead,
            AppPermissions.AttendanceManage,
            manager));
        var (rsp, page) =
            await client.GETAsync<GetSessionsEndpoint, GetSessionsRequest, Paging<SessionResponse>>(
                new() { IncludeDeleted = true });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var editable = page.Data.Single(r => r.Id == active.Id);
        editable.CanEdit.ShouldBe(manager);
        editable.CanDelete.ShouldBe(manager);
        editable.CanRestore.ShouldBeFalse();
        editable.RestoreDenialReason.ShouldBe(RecordActionDenialCode.RecordNotDeleted);
        var deleted = page.Data.Single(r => r.Id == archived.Id);
        deleted.CanEdit.ShouldBeFalse();
        deleted.CanDelete.ShouldBeFalse();
        deleted.CanRestore.ShouldBe(manager);
        deleted.EditDenialReason.ShouldBe(RecordActionDenialCode.RecordDeleted);
        page.Data.Single(r => r.Id == other.Id).CanEdit.ShouldBeFalse();
        var (_, detail) =
            await client.GETAsync<GetSessionEndpoint, GetSessionRequest, SessionResponse>(new() { Id = active.Id });
        detail.CanEdit.ShouldBe(editable.CanEdit);
        detail.CanDelete.ShouldBe(editable.CanDelete);
        ScopedRecordTestData.NewKey(client);
        var (remove, _) = await client.DELETEAsync<DeleteSessionEndpoint, DeleteSessionRequest, EmptyResponse>(
                              new()
                              {
                                  Id = active.Id,
                                  IfMatch = ConcurrencyTokenHelper.ToHeader(editable.ConcurrencyToken)
                              });
        remove.StatusCode.ShouldBe(manager ? HttpStatusCode.NoContent : HttpStatusCode.NotFound);
        ScopedRecordTestData.NewKey(client);
        var (restore, restored) =
            await client.POSTAsync<RestoreSessionEndpoint, RestoreSessionRequest, SessionResponse>(
                new()
                    { Id = archived.Id, IfMatch = ConcurrencyTokenHelper.ToHeader(deleted.ConcurrencyToken) });
        restore.StatusCode.ShouldBe(manager ? HttpStatusCode.OK : HttpStatusCode.NotFound);

        if (manager)
        {
            restored.CanEdit.ShouldBeTrue();
            restored.CanDelete.ShouldBeTrue();
            restored.CanRestore.ShouldBeFalse();
        }
    }

    [Fact]
    public async Task RestoreCapability_DeniesKnownOverlap_UsingMutationConflictCheck()
    {
        AttendanceSession archived = null!;
        var start = new DateTime(2026, 2, 18, 9, 0, 0, DateTimeKind.Utc);
        await ExecuteDbContextAsync(async db =>
        {
            var people = await ScopedRecordTestData.SeedAsync(db, DefaultOrganizationId, DefaultEmployeeId);
            archived = new()
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = people.Report.Id,
                Date = DateOnly.FromDateTime(start),
                CheckIn = start, CheckOut = start.AddHours(1), DeletedAt = DateTime.UtcNow
            };
            db.AttendanceSessions.Add(archived);
            db.AttendanceSessions.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = people.Report.Id, Date = archived.Date,
                    CheckIn = start,
                    CheckOut = start.AddHours(1)
                });
            await db.SaveChangesAsync();
        });
        var client = CreateClient(c => ScopedRecordTestData.Configure(
            c,
            AppPermissions.AttendanceRead,
            AppPermissions.AttendanceManage,
            true));
        var (_, page) =
            await client.GETAsync<GetSessionsEndpoint, GetSessionsRequest, Paging<SessionResponse>>(
                new() { IncludeDeleted = true, Filter = $"Id={archived.Id}" });
        var row = page.Data.Single();
        row.CanRestore.ShouldBeFalse();
        row.RestoreDenialReason.ShouldBe(RecordActionDenialCode.SessionOverlap);
        var (restore, _) = await client.POSTAsync<RestoreSessionEndpoint, RestoreSessionRequest, EmptyResponse>(
                               new()
                               {
                                   Id = archived.Id, IfMatch = ConcurrencyTokenHelper.ToHeader(row.ConcurrencyToken)
                               });
        restore.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task GetSessions_SupervisorView_FiltersBySubordinatesImplicitlyAndEnrichesDetails()
    {
        var subUserId = Guid.NewGuid();
        var dept = new Department
        {
            OrganizationId = DefaultOrganizationId,
            BranchId = DefaultBranchId,
            Name = "Operations Dept"
        };
        var subEmp = new Employee
        {
            UserId = subUserId,
            OrganizationId = DefaultOrganizationId,
            EmployeeCode = "SUB-OPS-01",
            Status = EmployeeStatus.Active,
            Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId }],
            Assignments =
            [
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId,
                    Department = dept
                }
            ]
        };

        var unUserId = Guid.NewGuid();
        var unEmp = new Employee
        {
            UserId = unUserId,
            OrganizationId = DefaultOrganizationId,
            Status = EmployeeStatus.Active,
            Assignments =
            [
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                }
            ]
        };

        var magicDate = DateOnly.FromDateTime(DateTime.UtcNow.AddYears(5));

        await ExecuteDbContextAsync(async db =>
        {
            db.Departments.Add(dept);
            db.Users.Add(
                new()
                {
                    Id = subUserId,
                    ClerkId = $"c_{subUserId:N}",
                    Email = $"sub2_{subUserId:N}@test.com",
                    FirstName = "Alex",
                    LastName = "Sub",
                    OrganizationId = DefaultOrganizationId
                });
            db.Employees.Add(subEmp);

            db.Users.Add(
                new()
                {
                    Id = unUserId,
                    ClerkId = $"c_{unUserId:N}",
                    Email = $"un_{unUserId:N}@test.com",
                    FirstName = "Un",
                    LastName = "Emp",
                    OrganizationId = DefaultOrganizationId
                });
            db.Employees.Add(unEmp);

            await db.SaveChangesAsync();

            await db.AttendanceSessions.AddRangeAsync(
                new AttendanceSession
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = subEmp.Id,
                    Date = magicDate,
                    CheckIn = DateTime.UtcNow
                },
                new AttendanceSession
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = unEmp.Id,
                    Date = magicDate,
                    CheckIn = DateTime.UtcNow
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var req = new GetSessionsRequest { Filter = $"Date={magicDate:yyyy-MM-dd}" };

        var (rsp, res) = await client.GETAsync<GetSessionsEndpoint, GetSessionsRequest, Paging<SessionResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);

        var session = res.Data.First();
        session.EmployeeId.ShouldBe(subEmp.Id);
        session.EmployeeCode.ShouldBe("SUB-OPS-01");
        session.EmployeeName.ShouldBe("Alex Sub");
        session.BranchId.ShouldBe(DefaultBranchId);
        session.BranchName.ShouldNotBeNull();
        session.DepartmentId.ShouldBe(dept.Id);
        session.DepartmentName.ShouldBe("Operations Dept");
    }

    [Fact]
    public async Task GetSessions_IncludeDeleted_RespectsFlag()
    {
        var targetDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(50));

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    Date = targetDate,
                    CheckIn = DateTime.UtcNow,
                    DeletedAt = DateTime.UtcNow
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        var reqActive = new GetSessionsRequest { Filter = $"Date={targetDate:yyyy-MM-dd}" };
        var (rspActive, resActive) =
            await client.GETAsync<GetSessionsEndpoint, GetSessionsRequest, Paging<SessionResponse>>(reqActive);

        rspActive.StatusCode.ShouldBe(HttpStatusCode.OK);
        resActive.ShouldNotBeNull();
        resActive.Data.Count().ShouldBe(0);

        var reqDeleted = new GetSessionsRequest { Filter = $"Date={targetDate:yyyy-MM-dd}", IncludeDeleted = true };
        var (rspDeleted, resDeleted) =
            await client.GETAsync<GetSessionsEndpoint, GetSessionsRequest, Paging<SessionResponse>>(reqDeleted);

        rspDeleted.StatusCode.ShouldBe(HttpStatusCode.OK);
        resDeleted.ShouldNotBeNull();
        resDeleted.Data.Count().ShouldBe(1);
    }

    [Fact]
    public async Task GetSessions_FilterByEmployeeCode_ReturnsMatchingRecord()
    {
        var testCode = $"SES-{Guid.NewGuid():N}"[..12].ToUpperInvariant();
        var empId = Guid.NewGuid();
        var sessionDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-2));

        await ExecuteDbContextAsync(async db =>
        {
            var u = new User
            {
                Id = Guid.NewGuid(),
                ClerkId = $"c_{Guid.NewGuid():N}",
                Email = $"ses_{Guid.NewGuid():N}@test.com",
                FirstName = "Sam",
                LastName = "Taylor",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(u);

            var e = new Employee
            {
                Id = empId,
                UserId = u.Id,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                EmployeeCode = testCode,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(e);

            var s = new AttendanceSession
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = empId,
                Date = sessionDate,
                CheckIn = DateTime.UtcNow
            };
            db.AttendanceSessions.Add(s);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var req = new GetSessionsRequest
        {
            Filter = $"EmployeeCode={testCode}"
        };

        var (rsp, res) =
            await client.GETAsync<GetSessionsEndpoint, GetSessionsRequest, Paging<SessionResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);

        var result = res.Data.First();
        result.EmployeeCode.ShouldBe(testCode);
        result.EmployeeName.ShouldBe("Sam Taylor");
        result.BranchId.ShouldBe(DefaultBranchId);
        result.Date.ShouldBe(sessionDate);
    }
}