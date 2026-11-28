using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Productivity;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Productivity;

public class GetMyDailyProductivitiesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetMyProductivities_ReturnsOwnLogsWithCalculatedMetrics()
    {
        var other = new Employee
        {
            OrganizationId = DefaultOrganizationId,
            UserId = Guid.NewGuid(),
            User = new()
            {
                OrganizationId = DefaultOrganizationId,
                Id = Guid.NewGuid(),
                ClerkId = "ot-" + Guid.NewGuid().ToString("N"),
                Email = Guid.NewGuid().ToString("N") + "@a.com",
                FirstName = "Other",
                LastName = "Person"
            },
            Assignments =
            [
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                }
            ]
        };

        var myLog = new DailyProductivityLog
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = new(2023, 1, 1),
            TotalTrackedSeconds = 3600,
            TotalIdleSeconds = 600
        };
        var otherLog = new DailyProductivityLog
        {
            OrganizationId = DefaultOrganizationId,
            Employee = other,
            Date = new(2023, 1, 1),
            TotalTrackedSeconds = 7200,
            TotalIdleSeconds = 600
        };

        await ExecuteDbContextAsync(async db =>
        {
            await db.Employees.AddAsync(other);
            await db.DailyProductivityLogs.AddRangeAsync(myLog, otherLog);
            await db.SaveChangesAsync();
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Remove("X-Test-EmployeeId");
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", DefaultEmployeeId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });
        var req = new GridifyQuery { Page = 1, PageSize = 10 };

        var (rsp, res) =
            await client
                .GETAsync<GetMyDailyProductivitiesEndpoint, GridifyQuery, Paging<DailyProductivityLogResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Count.ShouldBe(1);

        var item = res.Data.Single();
        item.Id.ShouldBe(myLog.Id);
        item.ActiveSeconds.ShouldBe(3000);
        item.FocusPercentage.ShouldBe(83);
        item.BranchId.ShouldBe(DefaultBranchId);
        item.BranchName.ShouldNotBeNull();
    }
}