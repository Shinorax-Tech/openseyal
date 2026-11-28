using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.AuditLogs.Logs;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.AuditLogs.Logs;

public class GetAuditLogTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetAuditLog_ValidId_ReturnsSuccessfully()
    {
        var auditLogId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var auditLog = new AuditLog
            {
                OrganizationId = DefaultOrganizationId,
                UserId = DefaultUserId,

                // Testing nullable EmployeeId scenario
                EmployeeId = null,
                ActionType = AuditActionType.Custom,
                Summary = "Role deleted",
                EntityId = Guid.NewGuid().ToString(),
                EntityType = "Role"
            };
            db.AuditLogs.Add(auditLog);
            await db.SaveChangesAsync();
            auditLogId = auditLog.Id;
        });

        var client = CreateClient();
        var request = new GetAuditLogRequest { Id = auditLogId };

        var (rsp, res) = await client.GETAsync<GetAuditLogEndpoint, GetAuditLogRequest, AuditLogResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(auditLogId);
        res.Summary.ShouldBe("Role deleted");
        res.UserName.ShouldNotBeNullOrEmpty();
        res.EmployeeName.ShouldBeNull(); // Since we left it null in the DB
    }

    [Fact]
    public async Task GetAuditLog_InvalidId_ReturnsNotFound()
    {
        var client = CreateClient();
        var request = new GetAuditLogRequest { Id = Guid.NewGuid() };

        var (rsp, _) = await client.GETAsync<GetAuditLogEndpoint, GetAuditLogRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task GetAuditLog_WithoutPermission_ReturnsForbidden()
    {
        var auditLogId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var auditLog = new AuditLog
            {
                OrganizationId = DefaultOrganizationId,
                Summary = "Test",
                EntityId = "123",
                EntityType = "Test"
            };
            db.AuditLogs.Add(auditLog);
            await db.SaveChangesAsync();
            auditLogId = auditLog.Id;
        });

        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var request = new GetAuditLogRequest { Id = auditLogId };

        var (rsp, _) = await client.GETAsync<GetAuditLogEndpoint, GetAuditLogRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}