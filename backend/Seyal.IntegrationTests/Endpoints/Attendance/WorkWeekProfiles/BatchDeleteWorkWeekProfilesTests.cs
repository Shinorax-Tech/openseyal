using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.WorkWeekProfiles;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.WorkWeekProfiles;

public class BatchDeleteWorkWeekProfilesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchDelete_Unassigned_SoftDeletesSuccessfully()
    {
        var profile1 = new WorkWeekProfile
            { OrganizationId = DefaultOrganizationId, Name = $"ToSoftDelete1-{Guid.NewGuid():N}" };
        var profile2 = new WorkWeekProfile
            { OrganizationId = DefaultOrganizationId, Name = $"ToSoftDelete2-{Guid.NewGuid():N}" };

        await ExecuteDbContextAsync(async db =>
        {
            await db.WorkWeekProfiles.AddRangeAsync(profile1, profile2);
            await db.SaveChangesAsync();
        });

        var request = new BatchDeleteWorkWeekProfileRequest
        {
            Items =
            [
                new() { Id = profile1.Id, IfMatch = profile1.xmin.ToString() },
                new() { Id = profile2.Id, IfMatch = profile2.xmin.ToString() }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) = await client
                             .POSTAsync<BatchDeleteWorkWeekProfileEndpoint, BatchDeleteWorkWeekProfileRequest,
                                 BatchOperationResponse>(request);

        rsp.StatusCode.ShouldBe((HttpStatusCode)207);
        res.ShouldNotBeNull();
        res.Successful.Count.ShouldBe(2);

        // Verify standard queries filter them out
        (await FindEntityAsync<WorkWeekProfile>(profile1.Id)).ShouldBeNull();
        (await FindEntityAsync<WorkWeekProfile>(profile2.Id)).ShouldBeNull();

        // Verify soft-deleted rows still exist
        var softDeleted = await FindEntityAsync<WorkWeekProfile>(profile1.Id, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }

    [Fact]
    public async Task BatchDelete_AssignedToBranch_ReturnsConflict()
    {
        var safeProfile = new WorkWeekProfile
            { OrganizationId = DefaultOrganizationId, Name = $"Safe-{Guid.NewGuid():N}" };
        var lockedProfile = new WorkWeekProfile
            { OrganizationId = DefaultOrganizationId, Name = $"Locked-{Guid.NewGuid():N}" };

        var branch = new Branch
        {
            OrganizationId = DefaultOrganizationId,
            Name = $"WWP Branch {Guid.NewGuid():N}",
            Code = $"BR-{Guid.NewGuid().ToString()[..6]}",
            WorkWeekProfileId = lockedProfile.Id
        };

        await ExecuteDbContextAsync(async db =>
        {
            await db.WorkWeekProfiles.AddRangeAsync(safeProfile, lockedProfile);
            await db.SaveChangesAsync();

            db.Branches.Add(branch);
            await db.SaveChangesAsync();
        });

        var request = new BatchDeleteWorkWeekProfileRequest
        {
            Items =
            [
                new() { Id = safeProfile.Id, IfMatch = safeProfile.xmin.ToString() },
                new() { Id = lockedProfile.Id, IfMatch = lockedProfile.xmin.ToString() }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) = await client
                             .POSTAsync<BatchDeleteWorkWeekProfileEndpoint, BatchDeleteWorkWeekProfileRequest,
                                 BatchOperationResponse>(request);

        rsp.StatusCode.ShouldBe((HttpStatusCode)207);
        res.ShouldNotBeNull();

        res.Successful.Count.ShouldBe(1);
        res.Successful.First().Id.ShouldBe(safeProfile.Id);

        res.Failed.Count.ShouldBe(1);
        res.Failed.First().Status.ShouldBe(409);
        res.Failed.First().Errors.ShouldContainKey("Branches");
    }
}