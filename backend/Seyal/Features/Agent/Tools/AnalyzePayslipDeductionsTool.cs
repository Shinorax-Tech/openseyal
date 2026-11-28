using System.Text.Json;
using OpenAI.Chat;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Agent.Tools;

public class AnalyzePayslipDeductionsTool(AppDbContext dbContext, IPermissionCacheService permissionCache) : IAgentTool
{
    public string Name => "analyze_payslip_deductions";

    public string Description
        => "Compares deductions between the latest payslip and the previous one to explain drops in net pay. Returns raw JSON data.";

    public string[] RequiredPermissions => [];

    public ChatTool GetToolDefinition()
        => ChatTool.CreateFunctionTool(
            Name,
            Description,
            BinaryData.FromBytes(
                """
                    {
                        "type": "object",
                        "properties": {
                            "targetEmployeeId": { "type": ["string", "null"], "description": "The GUID of the employee. If not provided, fetches for the current user." }
                        },
                        "additionalProperties": false
                    }
                    """u8.ToArray()));

    public async Task<AgentToolResult> ExecuteAsync(string argumentsJson,
                                                    Guid organizationId,
                                                    Guid employeeId,
                                                    CancellationToken ct)
    {
        var actorUserId = await dbContext.Employees.AsNoTracking().Where(e => e.Id == employeeId)
                                         .Select(e => e.UserId).FirstOrDefaultAsync(ct);

        if (actorUserId == Guid.Empty)
            return AgentToolResult.Text("Error: Current employee not found.");

        var actorScopes = await permissionCache.GetUserScopesAsync(organizationId, actorUserId, ct);
        using var doc = JsonDocument.Parse(argumentsJson);
        var targetIdStr = doc.RootElement.TryGetProperty("targetEmployeeId", out var targetIdEl) &&
                          targetIdEl.ValueKind == JsonValueKind.String
                              ? targetIdEl.GetString()
                              : null;

        var targetEmployeeId = string.IsNullOrEmpty(targetIdStr) ? employeeId : Guid.Parse(targetIdStr);

        if (targetEmployeeId != employeeId)
        {
            var userPerms = await permissionCache.GetUserPermissionsAsync(organizationId, actorUserId, ct);
            var hasGlobalRead = userPerms.Contains(AppPermissions.PayrollRead);

            if (!hasGlobalRead)
            {
                var auditLog = new AuditLog
                {
                    OrganizationId = organizationId, EmployeeId = employeeId,
                    EntityType = "AI Agent", ActionType = AuditActionType.AiToolExecution,
                    Summary = $"Unauthorized AI request to analyze payslip for Employee {targetEmployeeId}",
                    Changes = argumentsJson
                };
                dbContext.AuditLogs.Add(auditLog);

                return AgentToolResult.Text(
                    "Error: You do not have permission to view payroll data for this employee.");
            }
        }

        var payslips = await dbContext.PaySlips.ApplyBranchScope(
                                          actorScopes.GetValueOrDefault(AppPermissions.PayrollRead) ??
                                          UserPermissionScope.None,
                                          employeeId,
                                          p => p.BranchId,
                                          p => p.EmployeeId)
                                      .AsNoTracking()
                                      .Include(p => p.LineItems)
                                      .Where(p => p.EmployeeId == targetEmployeeId &&
                                                  (p.Status == PayslipStatus.Generated ||
                                                   p.Status == PayslipStatus.Paid))
                                      .OrderByDescending(p => p.PayPeriodEnd)
                                      .Take(2)
                                      .ToListAsync(ct);

        if (payslips.Count == 0)
            return AgentToolResult.Text("No finalized payslips found to analyze.");

        dbContext.AuditLogs.Add(
            new()
            {
                OrganizationId = organizationId, EmployeeId = employeeId,
                EntityId = targetEmployeeId.ToString(), EntityType = "AI Agent Tool",
                ActionType = AuditActionType.AiToolExecution,
                Summary = $"AI Agent successfully analyzed payslip data for Employee {targetEmployeeId}.",
                Changes = argumentsJson
            });

        var results = payslips.Select(p => new
        {
            periodEnd = p.PayPeriodEnd,
            grossPay = p.GrossPay,
            netPay = p.NetPay,
            totalDeductions = p.TotalDeductions,
            totalLopDays = p.TotalLopDays,
            deductionBreakdown = p.LineItems
                                  .Where(li => li.ComponentType == PayslipLineItemType.Deduction ||
                                               li.ComponentType == PayslipLineItemType.Tax ||
                                               li.ComponentType == PayslipLineItemType.Statutory)
                                  .Select(li => new
                                  {
                                      name = li.ComponentName, amount = li.Amount, type = li.ComponentType.ToString()
                                  })
                                  .ToList()
        }).ToList();

        return AgentToolResult.Text(JsonSerializer.Serialize(results));
    }
}