using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.PublicHolidays;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.PublicHolidays;

public class GetMyPublicHolidaysTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetMyPublicHolidays_ReturnsOrganizationWideAndMatchingBranchHolidays()
    {
        var myBranch = new Branch
        {
            OrganizationId = DefaultOrganizationId, Name = "My Office Branch", Code = $"MOB-{Guid.NewGuid():N}"[..10]
        };
        var foreignBranch = new Branch
        {
            OrganizationId = DefaultOrganizationId, Name = "Foreign Office Branch",
            Code = $"FOB-{Guid.NewGuid():N}"[..10]
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.AddRange(myBranch, foreignBranch);
            await db.SaveChangesAsync();

            var employee = await db.Employees.Include(e => e.Assignments).FirstAsync(e => e.Id == DefaultEmployeeId);
            employee.Assignments.Single().BranchId = myBranch.Id;
            await db.SaveChangesAsync();

            db.PublicHolidays.AddRange(
                new PublicHoliday
                {
                    OrganizationId = DefaultOrganizationId, Name = "Global Christmas", Date = new(2026, 12, 25),
                    Type = PublicHolidayType.Mandatory, BranchId = null
                },
                new PublicHoliday
                {
                    OrganizationId = DefaultOrganizationId, Name = "My Regional Holiday", Date = new(2026, 12, 10),
                    Type = PublicHolidayType.Optional, BranchId = myBranch.Id
                },
                new PublicHoliday
                {
                    OrganizationId = DefaultOrganizationId, Name = "Foreign Regional Holiday", Date = new(2026, 12, 11),
                    Type = PublicHolidayType.Optional, BranchId = foreignBranch.Id
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var req = new GetMyPublicHolidaysRequest { Year = 2026 };

        var (rsp, res) =
            await client
                .GETAsync<GetMyPublicHolidaysEndpoint, GetMyPublicHolidaysRequest, List<PublicHolidayResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Count.ShouldBe(2);

        res.Any(h => h.Name == "Global Christmas").ShouldBeTrue();
        res.Any(h => h.Name == "My Regional Holiday").ShouldBeTrue();
        res.Any(h => h.Name == "Foreign Regional Holiday").ShouldBeFalse();

        // Cleanup
        await ExecuteDbContextAsync(async db =>
        {
            var cleanEmp = await db.Employees.Include(e => e.Assignments).FirstAsync(e => e.Id == DefaultEmployeeId);
            db.EmployeeAssignments.RemoveRange(cleanEmp.Assignments);
            cleanEmp.Assignments.Clear();
            await db.SaveChangesAsync();
        });
    }
}