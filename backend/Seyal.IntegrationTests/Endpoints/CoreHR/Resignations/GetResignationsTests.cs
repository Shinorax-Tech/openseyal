using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Features.CoreHR.Resignations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Resignations;

public class GetResignationsTests(SeyalAppFixture app) : ResignationTestBase(app)
{
    [Fact]
    public async Task GetResignations_AssignedSupervisorWithoutPermissions_CanReadAndApprove()
    {
        var request = await SubmitAsync();
        var client = await CreateApproverClientAsync(request.ConcurrencyToken);
        var supervisor = Guid.Parse(client.DefaultRequestHeaders.GetValues("X-Test-EmployeeId").Single());
        App.StorageServiceMock.SetupGet(s => s.PublicCdnPrefix).Returns("https://avatars.test/");
        await ExecuteDbContextAsync(async db =>
        {
            db.ProfileImages.Add(
                new()
                {
                    EmployeeId = DefaultEmployeeId, Type = ImageType.Employee,
                    ObjectKey = "public/employees/avatar.png"
                });
            (await db.Employees.SingleAsync(e => e.Id == DefaultEmployeeId)).Supervisors.Add(
                new() { OrganizationId = DefaultOrganizationId, SupervisorId = supervisor });
            await db.SaveChangesAsync();
        });
        client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        var (read, page) =
            await client.GETAsync<GetResignationsEndpoint, GetResignationsRequest, Paging<ResignationResponse>>(new());
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Count.ShouldBe(1);
        page.Data.Single().Id.ShouldBe(request.Id);
        page.Data.Single().EmployeeProfileImageUrl.ShouldBe("https://avatars.test/public/employees/avatar.png");
        var (approval, _) =
            await client.ReviewAsync<EmptyResponse>(
                this,
                ApprovalRequestType.Resignation,
                ApprovalDecision.Approve,
                false,
                new() { Id = request.Id });
        approval.StatusCode.ShouldBe(HttpStatusCode.OK);
    }
}