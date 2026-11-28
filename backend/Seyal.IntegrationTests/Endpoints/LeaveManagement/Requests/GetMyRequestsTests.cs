using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.LeaveManagement;
using Seyal.Features.LeaveManagement.Requests;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;
using File = Seyal.Domain.Entities.File;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Requests;

public class GetMyRequestsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetMyRequests_ReturnsPaginatedRequestsForSelf()
    {
        var reasonIdentifier = $"SelfReq_{Guid.NewGuid():N}";
        var fileId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var file = new File
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                UploadedById = DefaultEmployeeId,
                Name = "sick_note.pdf",
                ContentType = "application/pdf",
                Purpose = FilePurpose.LeaveProof
            };
            db.Files.Add(file);

            await db.LeaveRequests.AddRangeAsync(
                new LeaveRequest
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
                    EndDate = DateOnly.FromDateTime(DateTime.UtcNow), TotalDays = 1, Type = LeaveType.Casual,
                    Status = RequestStatus.Pending, Reason = reasonIdentifier, Proof = file
                },
                new LeaveRequest
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    StartDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)),
                    EndDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(1)), TotalDays = 1, Type = LeaveType.Sick,
                    Status = RequestStatus.Approved, Reason = reasonIdentifier
                });

            // Add a request for another employee to ensure it's filtered out
            var otherUser = new User
            {
                Id = Guid.NewGuid(), ClerkId = Guid.NewGuid().ToString(), Email = $"other_{Guid.NewGuid():N}@test.com",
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
            db.LeaveRequests.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = otherEmp.Id,
                    StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
                    EndDate = DateOnly.FromDateTime(DateTime.UtcNow), TotalDays = 1, Type = LeaveType.Unpaid,
                    Status = RequestStatus.Pending, Reason = reasonIdentifier
                });

            await db.SaveChangesAsync();
            fileId = file.Id;
        });

        var req = new GetMyRequestsRequest { Filter = $"Reason={reasonIdentifier}" };
        var client = CreateClient();

        var (rsp, res) =
            await client.GETAsync<GetMyRequestsEndpoint, GetMyRequestsRequest, Paging<MyLeaveRequestResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();

        // Verify only the 2 requests belonging to the active user are returned
        res.Data.Count().ShouldBe(2);
        res.Data.All(t => t.Reason == reasonIdentifier).ShouldBeTrue();

        var casualReq = res.Data.First(r => r.Type == LeaveType.Casual);
        casualReq.ProofId.ShouldBe(fileId);
    }
}