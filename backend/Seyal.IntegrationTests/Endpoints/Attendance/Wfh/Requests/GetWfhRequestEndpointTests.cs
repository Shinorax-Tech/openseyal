using System.Net;
using FastEndpoints;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public class GetWfhRequestEndpointTests(SeyalAppFixture app) : WfhTestBase(app)
{
    [Fact]
    public async Task AttendanceReaderCanFetchRequestByIdWithEtag()
    {
        var request = await SeedRequestAsync();

        var (response, body) = await CreateClient()
                                   .GETAsync<GetWfhRequestEndpoint, WfhIdRequest, WfhRequestResponse>(
                                       new() { Id = request.Id });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.Id.ShouldBe(request.Id);
        response.Headers.ETag?.Tag.ShouldBe($"\"{body.ConcurrencyToken}\"");
    }

    [Fact]
    public async Task AttendanceReaderWithoutEmployeeRecordCanFetchRequest()
    {
        var request = await SeedRequestAsync();
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.TryAddWithoutValidation("X-Test-EmployeeId", "none");
            c.DefaultRequestHeaders.TryAddWithoutValidation("X-Test-Permissions", AppPermissions.AttendanceRead);
        });

        var (response, body) =
            await client.GETAsync<GetWfhRequestEndpoint, WfhIdRequest, WfhRequestResponse>(new() { Id = request.Id });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.Id.ShouldBe(request.Id);
    }

    [Fact]
    public async Task SupervisorCanFetchDirectReportButNotUnrelatedRequest()
    {
        var own = await SeedRequestAsync();
        var unrelatedId = Guid.NewGuid();
        var reportRequestId = Guid.NewGuid();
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
            var report = new Employee
            {
                OrganizationId = DefaultOrganizationId,
                User = reportUser,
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
            db.WfhRequests.Add(
                new()
                {
                    Id = unrelatedId,
                    OrganizationId = DefaultOrganizationId,
                    Employee = new()
                    {
                        OrganizationId = DefaultOrganizationId,
                        JoinedAt = Today,
                        Status = EmployeeStatus.Active,
                        User = new()
                        {
                            OrganizationId = DefaultOrganizationId,
                            ClerkId = $"unrelated_{Guid.NewGuid():N}",
                            Email = $"unrelated_{Guid.NewGuid():N}@seyal.com"
                        },
                        Assignments =
                        [
                            new()
                            {
                                OrganizationId = DefaultOrganizationId, EffectiveFrom = Today,
                                BranchId = DefaultBranchId
                            }
                        ]
                    },
                    StartDate = Today, EndDate = Today, TotalDays = 1,
                    Reason = "Unrelated request", Status = RequestStatus.Pending
                });
            db.WfhRequests.Add(
                new()
                {
                    Id = reportRequestId,
                    OrganizationId = DefaultOrganizationId,
                    Employee = report,
                    StartDate = Today,
                    EndDate = Today,
                    TotalDays = 1,
                    Reason = "Remote assignment",
                    Status = RequestStatus.Pending
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient(c =>
            c.DefaultRequestHeaders.TryAddWithoutValidation("X-Test-Permissions", "not_attendance_read"));
        var (reportResponse, reportBody) = await client.GETAsync<GetWfhRequestEndpoint, WfhIdRequest,
                                               WfhRequestResponse>(new() { Id = reportRequestId });
        var (unrelatedResponse, _) = await client.GETAsync<GetWfhRequestEndpoint, WfhIdRequest,
                                         WfhRequestResponse>(new() { Id = unrelatedId });

        reportResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        reportBody.EmployeeName.ShouldBe("Direct Report");
        unrelatedResponse.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var (ownResponse, ownBody) = await client.GETAsync<GetWfhRequestEndpoint, WfhIdRequest,
                                         WfhRequestResponse>(new() { Id = own.Id });
        ownResponse.StatusCode.ShouldBe(HttpStatusCode.OK);
        ownBody.EmployeeId.ShouldBe(DefaultEmployeeId);
    }
}