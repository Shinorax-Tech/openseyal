using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.LeaveManagement;
using Seyal.Features.LeaveManagement.Requests;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Requests;

public class GetRequestsEndpointApprovalVisibilityTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task AssignedReviewer_SeesOnlyRequestsWithAnActionableApprovalStep()
    {
        var request = await SubmitAsync(ApprovalRequestType.Leave);
        var (http, page) = await Reviewer()
                               .GETAsync<GetRequestsEndpoint, GetRequestsRequest, Paging<EmployeeLeaveRequestResponse>>(
                                   new() { ActionableOnly = true, Filter = "CanApprove=true" });

        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        page.Count.ShouldBe(1);
        page.Data.Single().CanApprove.ShouldBeTrue();
        page.Data.Single().CanReject.ShouldBeTrue();
        page.Data.Single().CanOverride.ShouldBeFalse();
        page.Data.Single().ApprovalSteps.Count.ShouldBe(2);
        page.Data.Single().Id.ShouldBe(request.Id);
        var stepToken = await StepTokenAsync(ApprovalRequestType.Leave, request.Id);
        page.Data.Single().MyApprovalStepConcurrencyToken.ShouldBe(stepToken);
        page.Data.Single().ApprovalSteps.Single(s => s.ApproverEmployeeId == DefaultApproverId)
            .ConcurrencyToken.ShouldBe(stepToken);
        var (detailHttp, detail) = await Reviewer()
                                       .GETAsync<GetRequestEndpoint, GetRequestRequest, EmployeeLeaveRequestResponse>(
                                           new() { Id = request.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        detail.MyApprovalStepConcurrencyToken.ShouldBe(stepToken);
    }

    [Fact]
    public async Task RequestList_UsesDepartmentCapturedAtSubmission()
    {
        var originalDepartmentId = Guid.NewGuid();
        await ExecuteDbContextAsync(async db =>
        {
            db.Departments.Add(
                new()
                {
                    Id = originalDepartmentId,
                    OrganizationId = DefaultOrganizationId,
                    BranchId = DefaultBranchId,
                    Name = "Original department"
                });
            (await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == DefaultEmployeeId))
                .DepartmentId = originalDepartmentId;
            await db.SaveChangesAsync();
        });

        await SubmitAsync(ApprovalRequestType.Leave);
        await ExecuteDbContextAsync(async db =>
        {
            var destination = new Department
            {
                OrganizationId = DefaultOrganizationId,
                BranchId = DefaultBranchId,
                Name = "Destination"
            };
            db.Departments.Add(destination);
            (await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == DefaultEmployeeId))
                .DepartmentId = destination.Id;
            await db.SaveChangesAsync();
        });

        var (http, page) = await Reviewer()
                               .GETAsync<GetRequestsEndpoint, GetRequestsRequest, Paging<EmployeeLeaveRequestResponse>>(
                                   new() { ActionableOnly = true, Filter = "CanApprove=true" });

        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        page.Count.ShouldBe(1);
        page.Data.Single().DepartmentId.ShouldBe(originalDepartmentId);
        page.Data.Single().DepartmentName.ShouldBe("Original department");
    }
}