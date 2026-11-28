using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.Agent.Tools;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Tools;

public class GetLeaveBalanceToolTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public void RequiredPermissions_IsEmptyForSelfServiceAccess()
    {
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        new GetLeaveBalanceTool(db).RequiredPermissions.ShouldBeEmpty();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnBalance_WhenLeaveBalanceExists()
    {
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = DefaultOrganizationId;

        db.LeaveBalances.Add(
            new()
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                LeaveType = LeaveType.Earned,
                Balance = 12.5m
            });
        await db.SaveChangesAsync();

        var tool = new GetLeaveBalanceTool(db);
        var args = JsonSerializer.Serialize(new { leaveType = "Earned" });

        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        result.IsWidget.ShouldBeFalse();
        result.LlmMessage.ShouldContain("12.5"); // Accommodates 12.5 or 12.50
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnZero_WhenLeaveBalanceDoesNotExist()
    {
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = DefaultOrganizationId;

        var tool = new GetLeaveBalanceTool(db);
        var args = JsonSerializer.Serialize(new { leaveType = "Sick" });

        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        result.IsWidget.ShouldBeFalse();
        result.LlmMessage.ShouldContain("0 days");
    }
}