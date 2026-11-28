using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Seyal.Features.Common.Schema;
using Seyal.IntegrationTests.Endpoints.Announcements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services.Announcements;

public class AnnouncementPersistenceTests(SeyalAppFixture app) : AnnouncementTestBase(app)
{
    [Fact]
    public async Task AnnouncementReceipts_DuplicateAndMissingEmployee_RejectAtDatabaseBoundary()
    {
        var a = await SeedAsync();
        await ExecuteDbContextAsync(async db =>
        {
            db.AnnouncementReceipts.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, AnnouncementId = a.Id, EmployeeId = DefaultEmployeeId
                });
            await db.SaveChangesAsync();
        });
        await Should.ThrowAsync<DbUpdateException>(() => ExecuteDbContextAsync(async db =>
        {
            db.AnnouncementReceipts.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, AnnouncementId = a.Id, EmployeeId = DefaultEmployeeId
                });
            await db.SaveChangesAsync();
        }));
        await Should.ThrowAsync<DbUpdateException>(() => ExecuteDbContextAsync(async db =>
        {
            db.AnnouncementReceipts.Add(
                new() { OrganizationId = DefaultOrganizationId, AnnouncementId = a.Id, EmployeeId = Guid.NewGuid() });
            await db.SaveChangesAsync();
        }));
    }

    [Fact]
    public void AnnouncementSchemas_ExposeTypedEnumsAndOnlyImplementedOperations()
    {
        var schemas = SchemaRegistry.AllSchemas;
        schemas.ShouldContainKey("Announcements");
        schemas.ShouldContainKey("AnnouncementRecipients");
        var json = JsonSerializer.Serialize(schemas["Announcements"]);
        json.ShouldContain("Scheduled");
        json.ShouldContain("Urgent");
        json.ShouldContain("deletedAt");
        json.ShouldNotContain("ConcurrencyToken");
    }
}