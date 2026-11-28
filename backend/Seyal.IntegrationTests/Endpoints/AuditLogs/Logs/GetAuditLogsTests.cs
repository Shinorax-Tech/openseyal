using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.AuditLogs.Logs;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.AuditLogs.Logs;

public class GetAuditLogsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetAuditLogs_WithPermission_ReturnsPaginatedAndFiltered()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var log1 = new AuditLog
            {
                OrganizationId = DefaultOrganizationId,
                UserId = DefaultUserId,
                EmployeeId = DefaultEmployeeId,
                ActionType = AuditActionType.Custom,
                Summary = "Manual punch added",
                EntityId = Guid.NewGuid().ToString(),
                EntityType = "AttendanceSession"
            };
            var log2 = new AuditLog
            {
                OrganizationId = DefaultOrganizationId,
                UserId = DefaultUserId,
                ActionType = AuditActionType.Custom,
                Summary = "Settings updated",
                EntityId = DefaultOrganizationId.ToString(),
                EntityType = "Organization"
            };
            await db.AuditLogs.AddRangeAsync(log1, log2);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var request = new GetAuditLogsRequest
        {
            Filter = "EntityType=AttendanceSession"
        };

        var (rsp, res) =
            await client.GETAsync<GetAuditLogsEndpoint, GetAuditLogsRequest, Paging<AuditLogResponse>>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);

        var item = res.Data.First();
        item.Summary.ShouldBe("Manual punch added");
        item.EntityType.ShouldBe("AttendanceSession");

        // Ensure joins/projections worked safely
        item.UserName.ShouldNotBeNull();
        item.EmployeeName.ShouldNotBeNull();
    }

    [Fact]
    public async Task GetAuditLogs_WithoutPermission_ReturnsForbidden()
    {
        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var request = new GetAuditLogsRequest();

        var (rsp, _) = await client.GETAsync<GetAuditLogsEndpoint, GetAuditLogsRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}