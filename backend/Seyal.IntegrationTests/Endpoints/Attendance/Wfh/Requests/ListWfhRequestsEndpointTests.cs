using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class ListWfhRequestsEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Fact]
    public async Task HrListIncludesEmployeeCode()
    {
        App.StorageServiceMock.SetupGet(s => s.PublicCdnPrefix).Returns("https://avatars.test/");
        await ExecuteDbContextAsync(async db =>
        {
            db.ProfileImages.Add(
                new()
                {
                    EmployeeId = DefaultEmployeeId, Type = ImageType.Employee,
                    ObjectKey = "public/employees/avatar.png"
                });
            var employee = await db.Employees.FirstAsync(e => e.Id == DefaultEmployeeId);
            employee.EmployeeCode = "WFH-001";
            await db.SaveChangesAsync();
        });
        var request = await SeedRequestAsync();
        var (response, page) = await CreateClient()
                                   .GETAsync<ListWfhRequestsEndpoint, WfhListQuery, Paging<WfhRequestResponse>>(new());
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Data.Single().Id.ShouldBe(request.Id);
        page.Data.Single().EmployeeCode.ShouldBe("WFH-001");
        page.Data.Single().EmployeeProfileImageUrl.ShouldBe("https://avatars.test/public/employees/avatar.png");
    }
}