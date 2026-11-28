using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.LeaveManagement;
using Seyal.Features.LeaveManagement.Requests;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Requests;

public class GetRequestsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(false, false), InlineData(true, false), InlineData(true, true)]
    public async Task GetRequests_WithGlobalPermission_ReturnsPagingAndProjection(bool hasImage, bool deletedImage)
    {
        var reason = $"GlobalRead_{Guid.NewGuid():N}";

        App.StorageServiceMock.SetupGet(s => s.PublicCdnPrefix).Returns("https://avatars.test/");
        await ExecuteDbContextAsync(async db =>
        {
            var emp = await db.Employees.FirstAsync(e => e.Id == DefaultEmployeeId);
            emp.EmployeeCode = "EMP-LR-001";
            db.ProfileImages.Add(
                new()
                {
                    UserId = emp.UserId, Type = ImageType.User, ObjectKey = "public/users/fallback.png"
                });

            if (hasImage)
            {
                db.ProfileImages.Add(
                    new()
                    {
                        EmployeeId = emp.Id, Type = ImageType.Employee,
                        ObjectKey = "public/employees/avatar.png",
                        DeletedAt = deletedImage ? DateTime.UtcNow : null
                    });
            }

            await db.LeaveRequests.AddRangeAsync(
                new LeaveRequest
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
                    EndDate = DateOnly.FromDateTime(DateTime.UtcNow), TotalDays = 1m, Type = LeaveType.Sick,
                    Status = RequestStatus.Pending, Reason = reason
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var request = new GetRequestsRequest
        {
            Filter = $"Reason={reason}"
        };

        var (rsp, res) =
            await client.GETAsync<GetRequestsEndpoint, GetRequestsRequest, Paging<EmployeeLeaveRequestResponse>>(
                request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);

        var item = res.Data.First();
        item.Type.ShouldBe(LeaveType.Sick);
        item.TotalDays.ShouldBe(1.0m);
        item.Reason.ShouldBe(reason);
        item.EmployeeCode.ShouldBe("EMP-LR-001");
        if (hasImage && !deletedImage)
            item.EmployeeProfileImageUrl.ShouldBe("https://avatars.test/public/employees/avatar.png");
        else
            item.EmployeeProfileImageUrl.ShouldBeNull();
        (await rsp.Content.ReadAsStringAsync()).ShouldNotContain("employeeProfileImageObjectKey");
    }

    [Fact]
    public async Task GetRequests_FilteringByEmployeeCode_Succeeds()
    {
        var targetCode = $"LR-CODE-{Guid.NewGuid():N}"[..12];
        var customEmpId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"lr_{Guid.NewGuid():N}@t.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);
            var emp = new Employee
            {
                Id = customEmpId,
                OrganizationId = DefaultOrganizationId,
                UserId = user.Id,
                EmployeeCode = targetCode,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(emp);
            db.LeaveRequests.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = customEmpId,
                    StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
                    EndDate = DateOnly.FromDateTime(DateTime.UtcNow), TotalDays = 1m, Type = LeaveType.Casual,
                    Status = RequestStatus.Pending, Reason = "Vacation"
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var req = new GetRequestsRequest { Filter = $"EmployeeCode={targetCode}" };
        var (rsp, res) =
            await client.GETAsync<GetRequestsEndpoint, GetRequestsRequest, Paging<EmployeeLeaveRequestResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);
        res.Data.First().EmployeeCode.ShouldBe(targetCode);
        res.Data.First().EmployeeId.ShouldBe(customEmpId);
    }

    [Fact]
    public async Task GetRequests_AsSupervisorWithoutGlobalPermission_FiltersToSubordinates()
    {
        var reason = $"SupRead_{Guid.NewGuid():N}";
        var subEmpId = Guid.Empty;
        var unrelatedEmpId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            // Explicitly set up supervisor context
            var subUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = subUserId,
                    ClerkId = $"c_{subUserId:N}",
                    Email = $"sub_{subUserId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            var subEmp = new Employee
            {
                UserId = subUserId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId }],
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(subEmp);

            // Unrelated employee
            var unrelatedUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = unrelatedUserId,
                    ClerkId = $"c_{unrelatedUserId:N}",
                    Email = $"unrelated_{unrelatedUserId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            var unrelatedEmp = new Employee
            {
                UserId = unrelatedUserId,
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
            db.Employees.Add(unrelatedEmp);
            await db.SaveChangesAsync();

            await db.LeaveRequests.AddRangeAsync(
                new LeaveRequest
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = subEmp.Id,
                    StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
                    EndDate = DateOnly.FromDateTime(DateTime.UtcNow), TotalDays = 1m, Type = LeaveType.Casual,
                    Status = RequestStatus.Pending, Reason = reason
                },
                new LeaveRequest
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = unrelatedEmp.Id,
                    StartDate = DateOnly.FromDateTime(DateTime.UtcNow),
                    EndDate = DateOnly.FromDateTime(DateTime.UtcNow), TotalDays = 1m, Type = LeaveType.Casual,
                    Status = RequestStatus.Pending, Reason = reason
                });
            await db.SaveChangesAsync();
            subEmpId = subEmp.Id;
            unrelatedEmpId = unrelatedEmp.Id;
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); // Remove global read perms
        });

        var request = new GetRequestsRequest { Filter = $"Reason={reason}" };
        var (rsp, res) =
            await client.GETAsync<GetRequestsEndpoint, GetRequestsRequest, Paging<EmployeeLeaveRequestResponse>>(
                request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();

        // Should only retrieve subordinate requests
        var match = res.Data.Where(t => t.EmployeeId == subEmpId).ToList();
        match.Count.ShouldBe(1);
        match.First().Reason.ShouldBe(reason);

        res.Data.Any(t => t.EmployeeId == unrelatedEmpId).ShouldBeFalse();
    }
}