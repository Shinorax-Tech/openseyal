using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Policies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Policies;

public class RestoreAttendancePolicyTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RestoreAttendancePolicy_ValidSoftDeleted_Succeeds()
    {
        var branch = new Branch
            { OrganizationId = DefaultOrganizationId, Name = "Restore Branch", Code = $"RB-{Guid.NewGuid():N}"[..10] };
        var policy = new AttendancePolicy
        {
            OrganizationId = DefaultOrganizationId,
            BranchId = branch.Id,
            FullDayHours = 8m,
            HalfDayHours = 4m,
            DeletedAt = DateTime.UtcNow
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(branch);
            db.AttendancePolicies.Add(policy);
            await db.SaveChangesAsync();
        });

        var req = new RestoreAttendancePolicyRequest { Id = policy.Id };
        var client = CreateIdempotentClient(policy.xmin.ToString());

        var (rsp, _) =
            await client.POSTAsync<RestoreAttendancePolicyEndpoint, RestoreAttendancePolicyRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var restoredPolicy = await FindEntityAsync<AttendancePolicy>(policy.Id);
        restoredPolicy.ShouldNotBeNull();
        restoredPolicy.DeletedAt.ShouldBeNull();
    }

    [Fact]
    public async Task RestoreAttendancePolicy_DuplicateActivePolicy_ReturnsConflict()
    {
        var deletedPolicy = new AttendancePolicy
        {
            OrganizationId = DefaultOrganizationId,
            FullDayHours = 8m,
            HalfDayHours = 4m,
            DeletedAt = DateTime.UtcNow
        };

        var activePolicy = new AttendancePolicy
        {
            OrganizationId = DefaultOrganizationId,
            FullDayHours = 9m,
            HalfDayHours = 4.5m
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendancePolicies.Add(deletedPolicy);
            await db.SaveChangesAsync();
        });

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendancePolicies.Add(activePolicy);
            await db.SaveChangesAsync();
        });

        var req = new RestoreAttendancePolicyRequest { Id = deletedPolicy.Id };
        var client = CreateIdempotentClient(deletedPolicy.xmin.ToString());

        var (rsp, _) =
            await client.POSTAsync<RestoreAttendancePolicyEndpoint, RestoreAttendancePolicyRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task RestoreAttendancePolicy_OutdatedIfMatch_ReturnsPreconditionFailed()
    {
        var branch = new Branch
        {
            OrganizationId = DefaultOrganizationId, Name = "OCC Restore Branch", Code = $"ORB-{Guid.NewGuid():N}"[..10]
        };
        var policy = new AttendancePolicy
        {
            OrganizationId = DefaultOrganizationId,
            BranchId = branch.Id,
            FullDayHours = 8m,
            HalfDayHours = 4m,
            DeletedAt = DateTime.UtcNow
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(branch);
            db.AttendancePolicies.Add(policy);
            await db.SaveChangesAsync();
        });

        var req = new RestoreAttendancePolicyRequest { Id = policy.Id };
        var client = CreateIdempotentClient("9999999");

        var (rsp, _) =
            await client.POSTAsync<RestoreAttendancePolicyEndpoint, RestoreAttendancePolicyRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}