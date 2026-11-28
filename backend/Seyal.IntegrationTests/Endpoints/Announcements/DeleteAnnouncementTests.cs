using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Announcements;
using Seyal.Features.Announcements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Announcements;

public class DeleteAnnouncementTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task DeleteAnnouncement_Draft_SoftDeletesWithoutDeletingTargets()
    {
        var input = Input();
        input.TargetAllEmployees = false;
        Group(input).BranchIds = [DefaultBranchId];
        var a = await CreateAsync(input);
        var http = await CreateIdempotentClient(a.ConcurrencyToken)
                       .DELETEAsync<DeleteAnnouncementEndpoint, AnnouncementActionRequest>(new() { Id = a.Id });
        http.StatusCode.ShouldBe(HttpStatusCode.NoContent, await http.Content.ReadAsStringAsync());
        (await FindEntityAsync<Announcement>(a.Id)).ShouldBeNull();
        (await FindEntityAsync<Announcement>(a.Id, true))!.DeletedAt.ShouldNotBeNull();
        await ExecuteDbContextAsync(async db
            => (await db.AnnouncementBranchTargets.CountAsync(t => t.AnnouncementId == a.Id)).ShouldBe(1));
    }
}