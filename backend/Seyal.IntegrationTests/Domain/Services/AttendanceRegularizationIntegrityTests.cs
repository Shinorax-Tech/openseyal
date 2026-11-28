using Microsoft.EntityFrameworkCore;
using Npgsql;
using Seyal.Domain.Common;
using Seyal.Domain.Entities;
using Seyal.IntegrationTests.Endpoints.Attendance.Regularizations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services;

public class AttendanceRegularizationIntegrityTests(SeyalAppFixture app) : RegularizationTestBase(app)
{
    [Fact]
    public async Task DatabaseRejectsCheckoutBeforeCheckIn()
    {
        var request = await SubmitAsync();
        var ex = await Should.ThrowAsync<PostgresException>(() => ExecuteDbContextAsync(async db =>
        {
            await db.Database.ExecuteSqlAsync(
                $"UPDATE \"AttendanceRegularizationRequests\" SET \"CheckOut\" = \"CheckIn\" WHERE \"Id\" = {request.Id}");
        }));
        ex.SqlState.ShouldBe("23514");
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task DatabaseRejectsDateAndOwnershipRewrites(bool ownership)
    {
        var request = await SubmitAsync();
        var ex = await Should.ThrowAsync<PostgresException>(() => ExecuteDbContextAsync(async db =>
        {
            if (ownership)
            {
                await db.Database.ExecuteSqlAsync(
                    $"UPDATE \"AttendanceRegularizationRequests\" SET \"BranchName\" = 'rewritten' WHERE \"Id\" = {request.Id}");
            }
            else
            {
                await db.Database.ExecuteSqlAsync(
                    $"UPDATE \"AttendanceRegularizationRequests\" SET \"Date\" = {Today.AddDays(-1)} WHERE \"Id\" = {request.Id}");
            }
        }));
        ex.SqlState.ShouldBe("23514");
        (await FindEntityAsync<AttendanceRegularizationRequest>(request.Id))!.Date.ShouldBe(Today);
    }

    [Fact]
    public async Task ConcurrentSessionWritesRecheckOverlapUnderEmployeeLock()
    {
        var outcomes = await Task.WhenAll(
                           Enumerable.Range(0, 2).Select(async _ =>
                           {
                               try
                               {
                                   await SeedSessionAsync();

                                   return 200;
                               }
                               catch (ApiException ex) { return ex.StatusCode; }
                           }));
        outcomes.Order().ShouldBe([200, 409]);
        (await ExecuteDbContextAsync(db => db.AttendanceSessions.CountAsync())).ShouldBe(1);
    }

    [Fact]
    public async Task RestoringAnOverlappingSessionIsRejectedWithoutChangingDeletionState()
    {
        var deleted = await SeedSessionAsync();
        await ExecuteDbContextAsync(async db =>
        {
            (await db.AttendanceSessions.SingleAsync()).DeletedAt = Clock.Object.GetUtcNow().UtcDateTime;
            await db.SaveChangesAsync();
        });
        await SeedSessionAsync();
        var ex = await Should.ThrowAsync<ApiException>(() => ExecuteDbContextAsync(async db =>
        {
            (await db.AttendanceSessions.IgnoreQueryFilters(["SoftDelete"]).SingleAsync(s => s.Id == deleted.Id))
                .DeletedAt = null;
            await db.SaveChangesAsync();
        }));
        ex.StatusCode.ShouldBe(409);
        (await FindEntityAsync<AttendanceSession>(deleted.Id, true))!.DeletedAt.ShouldNotBeNull();
        (await ExecuteDbContextAsync(db => db.AttendanceSessions.CountAsync())).ShouldBe(1);
    }
}