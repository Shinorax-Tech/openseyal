using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.WorkWeekProfiles;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.WorkWeekProfiles;

public class DeleteWorkWeekProfileTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteWorkWeekProfile_Unassigned_SoftDeletesSuccessfully()
    {
        var profile = new WorkWeekProfile
            { OrganizationId = DefaultOrganizationId, Name = $"ToSoftDelete-{Guid.NewGuid():N}" };

        await ExecuteDbContextAsync(async db =>
        {
            db.WorkWeekProfiles.Add(profile);
            await db.SaveChangesAsync();
        });

        var request = new DeleteWorkWeekProfileRequest { Id = profile.Id };
        var client = CreateIdempotentClient(profile);

        var (rsp, _) =
            await client.DELETEAsync<DeleteWorkWeekProfileEndpoint, DeleteWorkWeekProfileRequest, EmptyResponse>(
                request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Verify standard queries filter the soft-deleted entity out
        var hidden = await FindEntityAsync<WorkWeekProfile>(profile.Id);
        hidden.ShouldBeNull();

        // Verify soft-deleted rows still exist on unfiltered state with DeletedAt populated
        var softDeleted = await FindEntityAsync<WorkWeekProfile>(profile.Id, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task DeleteWorkWeekProfile_AssignedToBranch_ReturnsConflict()
    {
        var profile = new WorkWeekProfile { OrganizationId = DefaultOrganizationId, Name = "Branch-Locked Schedule" };
        var branch = new Branch
        {
            OrganizationId = DefaultOrganizationId, Name = "WWP Locking Branch", Code = "BR-LOCK-1",
            WorkWeekProfileId = profile.Id
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.WorkWeekProfiles.Add(profile);
            await db.SaveChangesAsync();

            // Assign to branch
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
        });

        var request = new DeleteWorkWeekProfileRequest { Id = profile.Id };
        var client = CreateIdempotentClient(profile);

        var (rsp, _) =
            await client.DELETEAsync<DeleteWorkWeekProfileEndpoint, DeleteWorkWeekProfileRequest, EmptyResponse>(
                request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("branch(es) are currently assigned to it");
    }

    [Fact]
    public async Task DeleteWorkWeekProfile_AssignedToEmployee_ReturnsConflict()
    {
        var profile = new WorkWeekProfile { OrganizationId = DefaultOrganizationId, Name = "Employee-Locked Schedule" };

        await ExecuteDbContextAsync(async db =>
        {
            db.WorkWeekProfiles.Add(profile);
            await db.SaveChangesAsync();

            // Override employee profile
            var employee =
                await db.Employees.Include(e => e.Assignments)
                        .FirstAsync(e => e.OrganizationId == DefaultOrganizationId);
            employee.Assignments.Single().WorkWeekProfileId = profile.Id;
            await db.SaveChangesAsync();
        });

        var request = new DeleteWorkWeekProfileRequest { Id = profile.Id };
        var client = CreateIdempotentClient(profile);

        var (rsp, _) =
            await client.DELETEAsync<DeleteWorkWeekProfileEndpoint, DeleteWorkWeekProfileRequest, EmptyResponse>(
                request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("employee(s) have overridden schedules assigned to it");
    }
}