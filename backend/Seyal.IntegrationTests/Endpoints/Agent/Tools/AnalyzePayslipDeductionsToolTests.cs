using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Agent.Tools;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Agent.Tools;

public class AnalyzePayslipDeductionsToolTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ExecuteAsync_UnknownCallerRequestingAnotherEmployee_ReturnsEmployeeNotFound()
    {
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = DefaultOrganizationId;
        var permissionCache = new Mock<IPermissionCacheService>();
        var tool = new AnalyzePayslipDeductionsTool(db, permissionCache.Object);

        var result = await tool.ExecuteAsync(
                         JsonSerializer.Serialize(new { targetEmployeeId = Guid.NewGuid() }),
                         DefaultOrganizationId,
                         Guid.NewGuid(),
                         CancellationToken.None);

        result.LlmMessage.ShouldBe("Error: Current employee not found.");
        permissionCache.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task ExecuteAsync_ShouldReturnDeductionsBreakdown_WhenPayslipsExist()
    {
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = DefaultOrganizationId;

        // Create current and previous payslips
        var salary = new Salary
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, EffectiveFrom = new(2025, 1, 1),
            AnnualCtc = 100000
        };
        db.Salaries.Add(salary);
        await db.SaveChangesAsync();

        var payslip1 = new PaySlip
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, SalaryId = salary.Id,
            Status = PayslipStatus.Generated, PayPeriodEnd = DateOnly.FromDateTime(DateTime.UtcNow),
            GrossPay = 5000, TotalDeductions = 500, NetPay = 4500
        };
        payslip1.LineItems.Add(
            new()
            {
                OrganizationId = DefaultOrganizationId, ComponentName = "Tax", Amount = 500,
                ComponentType = PayslipLineItemType.Tax
            });

        db.PaySlips.Add(payslip1);
        await db.SaveChangesAsync();

        var permissionCache = new Mock<IPermissionCacheService>();
        permissionCache
            .Setup(p => p.GetUserScopesAsync(DefaultOrganizationId, DefaultUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Dictionary<string, UserPermissionScope>());
        var tool = new AnalyzePayslipDeductionsTool(db, permissionCache.Object);
        var args = JsonSerializer.Serialize(new { });

        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        result.IsWidget.ShouldBeFalse();
        result.LlmMessage.ShouldContain("deductionBreakdown");
        result.LlmMessage.ShouldContain("Tax");
        result.LlmMessage.ShouldContain("500");

        var audit = db.AuditLogs.Local.Single(a => a.ActionType == AuditActionType.AiToolExecution);
        audit.EntityId.ShouldBe(DefaultEmployeeId.ToString());
        audit.Changes.ShouldBe(args);
    }

    [Fact]
    public async Task ExecuteAsync_SubordinateWithoutPayrollRead_ReturnsAuthorizationError()
    {
        using var scope = App.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = DefaultOrganizationId;

        var subordinateUserId = Guid.NewGuid();
        var subordinateEmployeeId = Guid.NewGuid();
        db.Users.Add(
            new()
            {
                Id = subordinateUserId, ClerkId = $"c_{subordinateUserId:N}",
                Email = $"agent_deductions_subordinate_{subordinateUserId:N}@test.com",
                OrganizationId = DefaultOrganizationId
            });
        db.Employees.Add(
            new()
            {
                Id = subordinateEmployeeId,
                UserId = subordinateUserId,
                OrganizationId = DefaultOrganizationId,
                Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId }],
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            });
        await db.SaveChangesAsync();

        var permissionCache = new Mock<IPermissionCacheService>();
        permissionCache
            .Setup(p => p.GetUserPermissionsAsync(DefaultOrganizationId, DefaultUserId, It.IsAny<CancellationToken>()))
            .ReturnsAsync([]);
        var tool = new AnalyzePayslipDeductionsTool(db, permissionCache.Object);
        var args = JsonSerializer.Serialize(new { targetEmployeeId = subordinateEmployeeId });

        var result = await tool.ExecuteAsync(args, DefaultOrganizationId, DefaultEmployeeId, CancellationToken.None);

        result.IsWidget.ShouldBeFalse();
        result.LlmMessage.ShouldContain("do not have permission");
        permissionCache.Verify(
            p => p.GetUserPermissionsAsync(DefaultOrganizationId, DefaultUserId, It.IsAny<CancellationToken>()),
            Times.Once);
    }
}