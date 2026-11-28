using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Seyal.Data;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Agent.Tools;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Tools;

public class GetReimbursementStatusToolTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ExecuteAsync_ShouldReturnClaims_WhenExists()
    {
        // Arrange
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = DefaultOrganizationId;

        var component = new ReimbursementComponent
        {
            OrganizationId = DefaultOrganizationId, DisplayName = "Internet",
            ReimbursementType = ReimbursementType.InternetReimbursement
        };
        db.ReimbursementComponents.Add(component);
        await db.SaveChangesAsync();

        db.ReimbursementClaims.Add(
            new()
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                ReimbursementComponentId = component.Id,
                ClaimNumber = "CLM-001",
                ClaimDate = DateOnly.FromDateTime(DateTime.UtcNow),
                ClaimedAmount = 100,
                Status = RequestStatus.Approved
            });
        await db.SaveChangesAsync();

        var tool = new GetReimbursementStatusTool(db);
        var args = JsonSerializer.Serialize(new { limit = 5 });

        // Act
        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        // Assert
        result.IsWidget.ShouldBeFalse();
        result.LlmMessage.ShouldContain("CLM-001");
        result.LlmMessage.ShouldContain("Approved");
    }
}