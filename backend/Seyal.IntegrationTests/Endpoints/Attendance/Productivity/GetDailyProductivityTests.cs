using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Productivity;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Productivity;

public class GetDailyProductivityTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetProductivity_GlobalRead_SucceedsWithCalculationsAndHierarchies()
    {
        var branch = new Branch
        {
            OrganizationId = DefaultOrganizationId,
            Name = "Engineering HQ",
            Code = $"EHQ_{Guid.NewGuid():N}"[..10]
        };
        var dept = new Department
        {
            OrganizationId = DefaultOrganizationId,
            BranchId = branch.Id,
            Name = "Platform Engineering"
        };
        var log1 = new DailyProductivityLog
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = new(2023, 1, 1),
            TotalTrackedSeconds = 7200,
            TotalIdleSeconds = 1800
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(branch);
            db.Departments.Add(dept);
            await db.SaveChangesAsync();

            var emp = await db.Employees.Include(e => e.Assignments).SingleAsync(e => e.Id == DefaultEmployeeId);
            emp!.Assignments.Single().BranchId = branch.Id;
            emp.Assignments.Single().DepartmentId = dept.Id;

            await db.DailyProductivityLogs.AddAsync(log1);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var req = new GetDailyProductivityRequest { Id = log1.Id };
        var (rsp, res) =
            await client
                .GETAsync<GetDailyProductivityEndpoint, GetDailyProductivityRequest, DailyProductivityLogResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(log1.Id);
        res.ActiveSeconds.ShouldBe(5400);
        res.FocusPercentage.ShouldBe(75);
        res.BranchId.ShouldBe(branch.Id);
        res.BranchName.ShouldBe(branch.Name);
        res.DepartmentId.ShouldBe(dept.Id);
        res.DepartmentName.ShouldBe(dept.Name);
    }

    [Fact]
    public async Task GetProductivity_ZeroTrackedSeconds_FocusPercentageDefaultsTo100()
    {
        var logZero = new DailyProductivityLog
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = new(2023, 1, 10),
            TotalTrackedSeconds = 0,
            TotalIdleSeconds = 0
        };

        await ExecuteDbContextAsync(async db =>
        {
            await db.DailyProductivityLogs.AddAsync(logZero);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var (rsp, res) =
            await client
                .GETAsync<GetDailyProductivityEndpoint, GetDailyProductivityRequest, DailyProductivityLogResponse>(
                    new() { Id = logZero.Id });

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.ActiveSeconds.ShouldBe(0);
        res.FocusPercentage.ShouldBe(100);
    }

    [Fact]
    public async Task GetProductivity_SupervisorAccess_Succeeds()
    {
        var supervisorId = DefaultEmployeeId;
        var sub1 = new Employee
        {
            OrganizationId = DefaultOrganizationId,
            UserId = Guid.NewGuid(),
            User = new()
            {
                OrganizationId = DefaultOrganizationId,
                Id = Guid.NewGuid(),
                ClerkId = "s2-" + Guid.NewGuid().ToString("N"),
                Email = Guid.NewGuid().ToString("N") + "@a.com",
                FirstName = "Sub",
                LastName = "1"
            },
            Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = supervisorId }],
            Assignments =
            [
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                }
            ]
        };
        var logSub = new DailyProductivityLog
            { OrganizationId = DefaultOrganizationId, Employee = sub1, Date = new(2023, 1, 2) };

        await ExecuteDbContextAsync(async db =>
        {
            await db.Employees.AddAsync(sub1);
            await db.DailyProductivityLogs.AddAsync(logSub);
            await db.SaveChangesAsync();
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Remove("X-Test-EmployeeId");
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", supervisorId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });
        var req = new GetDailyProductivityRequest { Id = logSub.Id };
        var (rsp, res) =
            await client
                .GETAsync<GetDailyProductivityEndpoint, GetDailyProductivityRequest, DailyProductivityLogResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(logSub.Id);
    }

    [Fact]
    public async Task GetProductivity_SelfAccess_Succeeds()
    {
        var myLog = new DailyProductivityLog
            { OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = new(2023, 1, 3) };

        await ExecuteDbContextAsync(async db =>
        {
            await db.DailyProductivityLogs.AddAsync(myLog);
            await db.SaveChangesAsync();
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Remove("X-Test-EmployeeId");
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", DefaultEmployeeId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });
        var req = new GetDailyProductivityRequest { Id = myLog.Id };
        var (rsp, res) =
            await client
                .GETAsync<GetDailyProductivityEndpoint, GetDailyProductivityRequest, DailyProductivityLogResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(myLog.Id);
    }

    [Fact]
    public async Task GetProductivity_UnauthorizedAccess_ReturnsNotFound()
    {
        var other = new Employee
        {
            OrganizationId = DefaultOrganizationId,
            UserId = Guid.NewGuid(),
            User = new()
            {
                OrganizationId = DefaultOrganizationId,
                Id = Guid.NewGuid(),
                ClerkId = "o2-" + Guid.NewGuid().ToString("N"),
                Email = Guid.NewGuid().ToString("N") + "@a.com",
                FirstName = "O",
                LastName = "O"
            },
            Assignments =
            [
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                }
            ]
        };
        var otherLog = new DailyProductivityLog
            { OrganizationId = DefaultOrganizationId, Employee = other, Date = new(2023, 1, 4) };

        await ExecuteDbContextAsync(async db =>
        {
            await db.Employees.AddAsync(other);
            await db.DailyProductivityLogs.AddAsync(otherLog);
            await db.SaveChangesAsync();
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Remove("X-Test-EmployeeId");
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", DefaultEmployeeId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });
        var req = new GetDailyProductivityRequest { Id = otherLog.Id };
        var (rsp, res) =
            await client.GETAsync<GetDailyProductivityEndpoint, GetDailyProductivityRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetProductivity_InvalidId_ReturnsNotFound()
    {
        var client = CreateClient();
        var req = new GetDailyProductivityRequest { Id = Guid.NewGuid() };
        var (rsp, res) =
            await client.GETAsync<GetDailyProductivityEndpoint, GetDailyProductivityRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}