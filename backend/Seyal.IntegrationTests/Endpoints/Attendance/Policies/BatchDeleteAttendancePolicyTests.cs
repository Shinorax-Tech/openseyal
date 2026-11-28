using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Policies;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Policies;

public class BatchDeleteAttendancePolicyTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchDeleteAttendancePolicy_ValidItems_SoftDeletesSuccessfully()
    {
        var b1 = new Branch
            { OrganizationId = DefaultOrganizationId, Name = "DelBranch1", Code = $"DB1-{Guid.NewGuid():N}"[..10] };
        var b2 = new Branch
            { OrganizationId = DefaultOrganizationId, Name = "DelBranch2", Code = $"DB2-{Guid.NewGuid():N}"[..10] };
        var p1 = new AttendancePolicy
            { OrganizationId = DefaultOrganizationId, BranchId = b1.Id, FullDayHours = 8m, HalfDayHours = 4m };
        var p2 = new AttendancePolicy
            { OrganizationId = DefaultOrganizationId, BranchId = b2.Id, FullDayHours = 8m, HalfDayHours = 4m };

        await ExecuteDbContextAsync(async db =>
        {
            await db.Branches.AddRangeAsync(b1, b2);
            await db.AttendancePolicies.AddRangeAsync(p1, p2);
            await db.SaveChangesAsync();
        });

        var req = new BatchDeleteAttendancePolicyRequest
        {
            Items =
            [
                new() { Id = p1.Id, IfMatch = p1.xmin.ToString() },
                new() { Id = p2.Id, IfMatch = p2.xmin.ToString() }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeleteAttendancePolicyEndpoint, BatchDeleteAttendancePolicyRequest,
                    BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(2);

        // Verify entity cannot be found on a normal filtered query
        var active1 = await FindEntityAsync<AttendancePolicy>(p1.Id);
        active1.ShouldBeNull();
        var active2 = await FindEntityAsync<AttendancePolicy>(p2.Id);
        active2.ShouldBeNull();

        // Verify entity can be found on an unfiltered query and has its timestamp set
        var deleted1 = await FindEntityAsync<AttendancePolicy>(p1.Id, true);
        var deleted2 = await FindEntityAsync<AttendancePolicy>(p2.Id, true);

        deleted1.ShouldNotBeNull();
        deleted1.DeletedAt.ShouldNotBeNull();
        deleted2.ShouldNotBeNull();
        deleted2.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task BatchDeleteAttendancePolicy_MixedSuccess_ReturnsPartialSuccess()
    {
        var branch = new Branch
            { OrganizationId = DefaultOrganizationId, Name = "MixedDelBranch", Code = $"MDB-{Guid.NewGuid():N}"[..10] };
        var policy = new AttendancePolicy
            { OrganizationId = DefaultOrganizationId, BranchId = branch.Id, FullDayHours = 8m, HalfDayHours = 4m };

        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(branch);
            db.AttendancePolicies.Add(policy);
            await db.SaveChangesAsync();
        });

        var fakeId = Guid.NewGuid();

        var req = new BatchDeleteAttendancePolicyRequest
        {
            Items =
            [
                new() { Id = policy.Id, IfMatch = policy.xmin.ToString() },
                new() { Id = fakeId, IfMatch = "0" }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeleteAttendancePolicyEndpoint, BatchDeleteAttendancePolicyRequest,
                    BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(1);

        res.Successful.Any(s => s.Id == policy.Id).ShouldBeTrue();

        var failure = res.Failed.First(f => f.Index == 1);
        failure.Status.ShouldBe(404);

        // Verify soft-deleted state
        var active = await FindEntityAsync<AttendancePolicy>(policy.Id);
        active.ShouldBeNull();

        var softDeleted = await FindEntityAsync<AttendancePolicy>(policy.Id, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }
}