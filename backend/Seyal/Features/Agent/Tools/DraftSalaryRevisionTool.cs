using System.Globalization;
using System.Text.Json;
using OpenAI.Chat;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Agent.Tools;

public class DraftSalaryRevisionTool(AppDbContext dbContext, ICurrentUserService currentUser) : IAgentTool
{
    public string Name => "draft_salary_revision";
    public string Description => "Drafts a salary revision form for a target employee.";
    public string[] RequiredPermissions => [AppPermissions.PayrollManage];

    public ChatTool GetToolDefinition()
        => ChatTool.CreateFunctionTool(
            Name,
            Description,
            BinaryData.FromBytes(
                """
                    {
                        "type": "object",
                        "properties": {
                            "targetEmployeeId": { "type": "string", "description": "The GUID of the employee whose salary is being revised." },
                            "newCtc": { "type": "number", "description": "The new Annual CTC amount." },
                            "effectiveFrom": { "type": "string", "description": "The date the revision takes effect, in YYYY-MM-DD format." }
                        },
                        "required": ["targetEmployeeId", "newCtc", "effectiveFrom"],
                        "additionalProperties": false
                    }
                    """u8.ToArray()));

    public async Task<AgentToolResult> ExecuteAsync(string argumentsJson,
                                                    Guid organizationId,
                                                    Guid employeeId,
                                                    CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(argumentsJson);
        var root = doc.RootElement;

        var targetIdStr = root.GetProperty("targetEmployeeId").GetString()!;
        var newCtc = root.GetProperty("newCtc").GetDecimal();
        var effectiveFromStr = root.GetProperty("effectiveFrom").GetString()!;

        if (!Guid.TryParse(targetIdStr, out var targetEmployeeId))
            return AgentToolResult.Text("Error: Invalid targetEmployeeId format.");

        if (!DateOnly.TryParse(effectiveFromStr, CultureInfo.InvariantCulture, out var effectiveFrom))
            return AgentToolResult.Text("Error: Invalid date format. Must be YYYY-MM-DD.");

        var employee = await dbContext.Employees.AuthorizeScope(currentUser, AppPermissions.PayrollManage)
                                      .Include(e => e.User)
                                      .AsNoTracking()
                                      .FirstOrDefaultAsync(e => e.Id == targetEmployeeId, ct);

        if (employee == null)
            return AgentToolResult.Text("Error: Target employee not found.");

        dbContext.AuditLogs.Add(
            new()
            {
                OrganizationId = organizationId, EmployeeId = employeeId,
                EntityId = targetEmployeeId.ToString(), EntityType = "AI Agent Tool",
                ActionType = AuditActionType.AiToolExecution,
                Summary = $"AI Agent successfully drafted salary revision data for Employee {targetEmployeeId}.",
                Changes = argumentsJson
            });

        return AgentToolResult.Widget(
            new
            {
                targetEmployeeId,
                employeeCode = employee.EmployeeCode,
                employeeName = $"{employee.User.FirstName} {employee.User.LastName}",
                newCtc,
                effectiveFrom
            });
    }
}