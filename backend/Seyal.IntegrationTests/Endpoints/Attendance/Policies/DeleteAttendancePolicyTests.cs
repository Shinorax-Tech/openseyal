using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Policies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Policies;

public class DeleteAttendancePolicyTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteAttendancePolicy_ValidId_SoftDeletesSuccessfully()
    {
        var branch = new Branch
        {
            OrganizationId = DefaultOrganizationId, Name = "Delete Policy Branch",
            Code = $"DPB-{Guid.NewGuid():N}"[..10]
        };
        var policy = new AttendancePolicy
        {
            OrganizationId = DefaultOrganizationId,
            BranchId = branch.Id,
            FullDayHours = 8m,
            HalfDayHours = 4m
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(branch);
            db.AttendancePolicies.Add(policy);
            await db.SaveChangesAsync();
        });

        var req = new DeleteAttendancePolicyRequest { Id = policy.Id };
        var client = CreateIdempotentClient(policy);

        var (rsp, _) =
            await client.DELETEAsync<DeleteAttendancePolicyEndpoint, DeleteAttendancePolicyRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Verify standard queries filter the soft-deleted entity out
        var hiddenPolicy = await FindEntityAsync<AttendancePolicy>(policy.Id);
        hiddenPolicy.ShouldBeNull();

        // Verify soft-deleted rows still exist on unfiltered state with DeletedAt populated
        var softDeletedPolicy = await FindEntityAsync<AttendancePolicy>(policy.Id, true);
        softDeletedPolicy.ShouldNotBeNull();
        softDeletedPolicy.DeletedAt.ShouldNotBeNull();
    }
}