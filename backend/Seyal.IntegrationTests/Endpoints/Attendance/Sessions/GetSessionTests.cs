using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Sessions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Sessions;

public class GetSessionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetSession_SupervisorView_WithoutGlobalPermissions_Succeeds()
    {
        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            Date = DateOnly.FromDateTime(DateTime.UtcNow),
            CheckIn = DateTime.UtcNow
        };

        var dept = new Department
        {
            OrganizationId = DefaultOrganizationId,
            BranchId = DefaultBranchId,
            Name = "Support Dept"
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Departments.Add(dept);

            var subUserId = Guid.NewGuid();
            var subUser = new User
            {
                Id = subUserId,
                ClerkId = $"c_{subUserId:N}",
                Email = $"sub_{subUserId:N}@test.com",
                FirstName = "Sub",
                LastName = "Employee",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(subUser);

            var subEmp = new Employee
            {
                UserId = subUserId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId }],
                EmployeeCode = "SUB-001",
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId,
                        DepartmentId = dept.Id
                    }
                ]
            };
            db.Employees.Add(subEmp);
            await db.SaveChangesAsync();

            session.EmployeeId = subEmp.Id;
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var req = new GetSessionRequest { Id = session.Id };
        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var (rsp, res) = await client.GETAsync<GetSessionEndpoint, GetSessionRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(session.Id);
        res.EmployeeName.ShouldBe("Sub Employee");
        res.EmployeeCode.ShouldBe("SUB-001");
        res.BranchId.ShouldBe(DefaultBranchId);
        res.BranchName.ShouldNotBeNull();
        res.DepartmentId.ShouldBe(dept.Id);
        res.DepartmentName.ShouldBe("Support Dept");
    }

    [Fact]
    public async Task GetSession_SelfView_WithoutGlobalPermissions_Succeeds()
    {
        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            EmployeeId = DefaultEmployeeId,
            Date = DateOnly.FromDateTime(DateTime.UtcNow),
            CheckIn = DateTime.UtcNow
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var req = new GetSessionRequest { Id = session.Id };
        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var (rsp, res) = await client.GETAsync<GetSessionEndpoint, GetSessionRequest, SessionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(session.Id);
        res.EmployeeName.ShouldNotBeNullOrWhiteSpace();
        res.BranchId.ShouldBe(DefaultBranchId);
    }

    [Fact]
    public async Task GetSession_UnrelatedEmployeeView_WithoutGlobalPermissions_ReturnsNotFound()
    {
        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId,
            Date = DateOnly.FromDateTime(DateTime.UtcNow),
            CheckIn = DateTime.UtcNow
        };

        await ExecuteDbContextAsync(async db =>
        {
            var unUserId = Guid.NewGuid();
            var unUser = new User
            {
                Id = unUserId,
                ClerkId = $"c_{unUserId:N}",
                Email = $"un_{unUserId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(unUser);

            var unEmp = new Employee
            {
                UserId = unUserId,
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
            db.Employees.Add(unEmp);
            await db.SaveChangesAsync();

            session.EmployeeId = unEmp.Id;
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        var req = new GetSessionRequest { Id = session.Id };
        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var (rsp, _) = await client.GETAsync<GetSessionEndpoint, GetSessionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}