using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.LeaveManagement;
using Seyal.Features.LeaveManagement.Requests;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;
using File = Seyal.Domain.Entities.File;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Requests;

public class GetMyRequestTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetMyRequest_OwnRequest_ReturnsSuccessfully()
    {
        var leaveRequestId = Guid.Empty;
        var fileId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var file = new File
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "medical_cert.pdf",
                ContentType = "application/pdf",
                Purpose = FilePurpose.LeaveProof
            };
            db.Files.Add(file);

            var request = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(6)),
                TotalDays = 2m,
                Type = LeaveType.Earned,
                Status = RequestStatus.Pending,
                Reason = "Vacation",
                Proof = file
            };
            db.LeaveRequests.Add(request);
            await db.SaveChangesAsync();

            leaveRequestId = request.Id;
            fileId = file.Id;
        });

        var req = new GetMyRequestRequest { Id = leaveRequestId };
        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetMyRequestEndpoint, GetMyRequestRequest, MyLeaveRequestResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        rsp.Headers.ETag.ShouldNotBeNull();
        rsp.Headers.ETag.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        res.Id.ShouldBe(leaveRequestId);
        res.Reason.ShouldBe("Vacation");
        res.ProofId.ShouldBe(fileId);
    }

    [Fact]
    public async Task GetMyRequest_OtherEmployeeRequest_ReturnsNotFound()
    {
        var leaveRequestId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var otherUser = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"other_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(otherUser);

            var otherEmp = new Employee
            {
                UserId = otherUser.Id,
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
            db.Employees.Add(otherEmp);

            var request = new LeaveRequest
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = otherEmp.Id,
                StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(5)),
                EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(6)),
                TotalDays = 2m,
                Type = LeaveType.Casual,
                Status = RequestStatus.Pending
            };
            db.LeaveRequests.Add(request);
            await db.SaveChangesAsync();
            leaveRequestId = request.Id;
        });

        var req = new GetMyRequestRequest { Id = leaveRequestId };
        var client = CreateClient();

        var (rsp, _) = await client.GETAsync<GetMyRequestEndpoint, GetMyRequestRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}