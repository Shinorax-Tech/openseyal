using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class ListWfhBalancesEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Fact]
    public async Task ListsChargedBalance()
    {
        await SeedPolicyAsync();
        await SeedRequestAsync();
        var (response, page) = await CreateClient()
                                   .GETAsync<ListWfhBalancesEndpoint, WfhBalanceListQuery,
                                       Paging<WfhBalanceDirectoryResponse>>(new());
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Count().ShouldBe(2);
        page.Data.Single(e => e.EmployeeId == DefaultEmployeeId).PendingDays.ShouldBe(1);
    }

    [Fact]
    public async Task SupervisorWithoutAttendanceReadSeesDirectReportsOnly()
    {
        var reportEmployeeId = Guid.NewGuid();
        await ExecuteDbContextAsync(async db =>
        {
            var reportUser = new User
            {
                OrganizationId = DefaultOrganizationId,
                ClerkId = $"c_{Guid.NewGuid():N}",
                Email = $"report_{Guid.NewGuid():N}@seyal.com",
                FirstName = "Direct",
                LastName = "Report"
            };
            db.Users.Add(reportUser);
            var report = new Employee
            {
                Id = reportEmployeeId,
                User = reportUser,
                OrganizationId = DefaultOrganizationId,
                Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId }],
                Status = EmployeeStatus.Active,
                JoinedAt = Today,
                DateOfBirth = Today.AddYears(-25),
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = Today, BranchId = DefaultBranchId
                    }
                ]
            };
            var balance = new WfhBalance
            {
                OrganizationId = DefaultOrganizationId,
                Employee = report,
                Period = WfhAllocationPeriod.Monthly,
                PeriodStart = new(2026, 10, 1),
                PeriodEnd = new(2026, 10, 31),
                AllottedDays = 4
            };
            db.WfhBalances.Add(balance);
            await db.SaveChangesAsync();
        });

        var client = CreateClient(c
            => c.DefaultRequestHeaders.TryAddWithoutValidation("X-Test-Permissions", "not_attendance_read"));
        var (response, page) = await client.GETAsync<ListWfhBalancesEndpoint, WfhBalanceListQuery,
                                   Paging<WfhBalanceDirectoryResponse>>(new());

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Select(b => b.EmployeeId).ShouldBe([reportEmployeeId]);
    }
}