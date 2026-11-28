using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Productivity;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Productivity;

public class GetDailyProductivitiesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetProductivities_WithGlobalRead_ReturnsAllLogsAndCalculatedFields()
    {
        var branch = new Branch
        {
            OrganizationId = DefaultOrganizationId,
            Name = $"ProdBranch_{Guid.NewGuid():N}",
            Code = $"PB_{Guid.NewGuid():N}"[..10]
        };
        var dept = new Department
        {
            OrganizationId = DefaultOrganizationId,
            BranchId = branch.Id,
            Name = "Prod Dept"
        };

        var e2 = new Employee
        {
            OrganizationId = DefaultOrganizationId,
            UserId = Guid.NewGuid(),
            EmployeeCode = "EMP-P2",
            User = new()
            {
                OrganizationId = DefaultOrganizationId,
                Id = Guid.NewGuid(),
                ClerkId = "c2-" + Guid.NewGuid().ToString("N"),
                Email = Guid.NewGuid().ToString("N") + "@a.com",
                FirstName = "Charlie",
                LastName = "Day"
            },
            Assignments =
            [
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = default, Branch = branch, Department = dept
                }
            ]
        };

        var log1 = new DailyProductivityLog
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = new(2023, 1, 1),
            TotalTrackedSeconds = 3600,
            TotalIdleSeconds = 600
        };
        var log2 = new DailyProductivityLog
        {
            OrganizationId = DefaultOrganizationId,
            Employee = e2,
            Date = new(2023, 1, 1),
            TotalTrackedSeconds = 7200,
            TotalIdleSeconds = 1800
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(branch);
            db.Departments.Add(dept);
            await db.Employees.AddAsync(e2);
            await db.DailyProductivityLogs.AddRangeAsync(log1, log2);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var req = new GridifyQuery { Page = 1, PageSize = 10 };
        var (rsp, res) =
            await client
                .GETAsync<GetDailyProductivitiesEndpoint, GridifyQuery, Paging<DailyProductivityLogResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Count.ShouldBe(2);

        var item1 = res.Data.First(l => l.Id == log1.Id);
        item1.ActiveSeconds.ShouldBe(3000);
        item1.FocusPercentage.ShouldBe(83);

        var item2 = res.Data.First(l => l.Id == log2.Id);
        item2.ActiveSeconds.ShouldBe(5400);
        item2.FocusPercentage.ShouldBe(75);
        item2.BranchId.ShouldBe(branch.Id);
        item2.BranchName.ShouldBe(branch.Name);
        item2.DepartmentId.ShouldBe(dept.Id);
        item2.DepartmentName.ShouldBe(dept.Name);
    }

    [Fact]
    public async Task GetProductivities_AsSupervisor_ReturnsOnlySubordinates()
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
        var other = new Employee
        {
            OrganizationId = DefaultOrganizationId,
            UserId = Guid.NewGuid(),
            User = new()
            {
                OrganizationId = DefaultOrganizationId,
                Id = Guid.NewGuid(),
                ClerkId = "s3-" + Guid.NewGuid().ToString("N"),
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

        var logSub = new DailyProductivityLog
            { OrganizationId = DefaultOrganizationId, Employee = sub1, Date = new(2023, 1, 2) };
        var logOther = new DailyProductivityLog
            { OrganizationId = DefaultOrganizationId, Employee = other, Date = new(2023, 1, 2) };

        await ExecuteDbContextAsync(async db =>
        {
            await db.Employees.AddRangeAsync(sub1, other);
            await db.DailyProductivityLogs.AddRangeAsync(logSub, logOther);
            await db.SaveChangesAsync();
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Remove("X-Test-EmployeeId");
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", supervisorId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });
        var req = new GridifyQuery { Page = 1, PageSize = 10 };
        var (rsp, res) =
            await client
                .GETAsync<GetDailyProductivitiesEndpoint, GridifyQuery, Paging<DailyProductivityLogResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Count.ShouldBe(1);
        res.Data.Single().Id.ShouldBe(logSub.Id);
    }

    [Fact]
    public async Task GetProductivities_PaginationAndFiltering_Succeeds()
    {
        var log1 = new DailyProductivityLog
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = new(2023, 1, 1),
            TotalTrackedSeconds = 1000
        };
        var log2 = new DailyProductivityLog
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = new(2023, 1, 2),
            TotalTrackedSeconds = 5000
        };

        await ExecuteDbContextAsync(async db =>
        {
            await db.DailyProductivityLogs.AddRangeAsync(log1, log2);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var req = new GridifyQuery { Page = 1, PageSize = 10, Filter = "TotalTrackedSeconds > 2000" };
        var (rsp, res) =
            await client
                .GETAsync<GetDailyProductivitiesEndpoint, GridifyQuery, Paging<DailyProductivityLogResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Count.ShouldBe(1);
        res.Data.Single().Id.ShouldBe(log2.Id);
    }
}