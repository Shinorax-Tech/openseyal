using System.Text.Json;
using OpenAI.Chat;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Agent.Tools;

public class SearchEmployeeDirectoryTool(AppDbContext dbContext, IPermissionCacheService permissionCache) : IAgentTool
{
    public string Name => "search_employees";

    public string Description
        => "Searches the employee directory by name or employee code. Use this to find an employee's ID, Employee Code, and Department before calling other tools.";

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
                            "searchQuery": { "type": "string", "description": "The first name, last name, or employee code of the employee." }
                        },
                        "required": ["searchQuery"],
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
        var queryStr = doc.RootElement.GetProperty("searchQuery").GetString()!;

        var query = dbContext.Employees.ApplyBranchScope(
                                 actorScopes.GetValueOrDefault(AppPermissions.EmployeesRead) ??
                                 UserPermissionScope.None,
                                 employeeId,
                                 e => e.BranchId,
                                 e => e.Id,
                                 department: e => e.DepartmentId,
                                 directReport: e => e.Supervisors.Any(s => s.SupervisorId == employeeId))
                             .AsNoTracking()
                             .Include(e => e.User)
                             .Include(e => e.Department)
                             .Include(e => e.Designation)
                             .Where(e =>
                                 EF.Functions.ILike(e.User.FirstName, $"%{queryStr}%") ||
                                 EF.Functions.ILike(e.User.LastName, $"%{queryStr}%") ||
                                 (e.EmployeeCode != null && EF.Functions.ILike(e.EmployeeCode, $"%{queryStr}%")));

        var results = await query
                            .Take(5)
                            .Select(e => new
                            {
                                employeeId = e.Id,
                                employeeCode = e.EmployeeCode,
                                name = $"{e.User.FirstName} {e.User.LastName}",
                                email = e.User.Email,
                                department = e.Department != null ? e.Department.Name : "None",
                                designation = e.Designation != null ? e.Designation.Title : "None"
                            })
                            .ToListAsync(ct);

        if (results.Count == 0)
            return AgentToolResult.Text("No employees found matching that query in your accessible scope.");

        return AgentToolResult.Widget(results, "I found these employees matching your query.");
    }
}