using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Separations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Separations;

public class GetSeparationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetSeparation_Success_ReturnsProjectedData()
    {
        var separationId = Guid.Empty;
        var employeeId = Guid.Empty;
        var noticeDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-30));
        var lwd = DateOnly.FromDateTime(DateTime.UtcNow);

        await ExecuteDbContextAsync(async db =>
        {
            var userId = Guid.NewGuid();
            var user = new User
            {
                Id = userId, ClerkId = $"c_{userId:N}", Email = $"u_{userId:N}@test.com", FirstName = "John",
                LastName = "Doe", OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var employee = new Employee
            {
                UserId = userId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Separated,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(employee);

            var separation = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = employee.Id,
                SeparationType = SeparationType.Resignation,
                NoticeDate = noticeDate,
                LastWorkingDay = lwd,
                Reason = "Better opportunity",
                Pf = true,
                SettlementDone = false
            };
            db.EmployeeSeparations.Add(separation);
            await db.SaveChangesAsync();

            separationId = separation.Id;
            employeeId = employee.Id;
        });

        var req = new GetSeparationRequest { Id = separationId };
        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetSeparationEndpoint, GetSeparationRequest, SeparationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(separationId);
        res.EmployeeId.ShouldBe(employeeId);
        res.EmployeeName.ShouldBe("John Doe");
        res.SeparationType.ShouldBe(SeparationType.Resignation);
        res.NoticeDate.ShouldBe(noticeDate);
        res.LastWorkingDay.ShouldBe(lwd);
        res.Reason.ShouldBe("Better opportunity");
        res.Pf.ShouldBeTrue();
        res.SettlementDone.ShouldBeFalse();
        res.ConcurrencyToken.ShouldNotBeEmpty();
    }

    [Fact]
    public async Task GetSeparation_SelfReadWithoutGlobalPermission_Succeeds()
    {
        var userId = Guid.NewGuid();
        var employeeId = Guid.Empty;
        var separationId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var user = new User
            {
                Id = userId, ClerkId = $"c_{userId:N}", Email = $"u_{userId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(user);

            var employee = new Employee
            {
                UserId = userId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Separated,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(employee);

            var separation = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id,
                SeparationType = SeparationType.Termination,
                LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow)
            };
            db.EmployeeSeparations.Add(separation);
            await db.SaveChangesAsync();

            employeeId = employee.Id;
            separationId = separation.Id;
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", userId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", DefaultOrganizationId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", employeeId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });

        var req = new GetSeparationRequest { Id = separationId };
        var (rsp, res) = await client.GETAsync<GetSeparationEndpoint, GetSeparationRequest, SeparationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(separationId);
    }

    [Fact]
    public async Task GetSeparation_OtherReadWithoutPermission_ReturnsNotFound()
    {
        var separationId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var targetUserId = Guid.NewGuid();
            var targetUser = new User
            {
                Id = targetUserId, ClerkId = $"c_{targetUserId:N}", Email = $"u_{targetUserId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(targetUser);

            var targetEmployee = new Employee
            {
                UserId = targetUserId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Separated,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(targetEmployee);

            var separation = new EmployeeSeparation
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = targetEmployee.Id,
                SeparationType = SeparationType.Termination,
                LastWorkingDay = DateOnly.FromDateTime(DateTime.UtcNow)
            };
            db.EmployeeSeparations.Add(separation);
            await db.SaveChangesAsync();
            separationId = separation.Id;
        });

        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var req = new GetSeparationRequest { Id = separationId };
        var (rsp, _) = await client.GETAsync<GetSeparationEndpoint, GetSeparationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}