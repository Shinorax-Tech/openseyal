using System.Text.Json;
using OpenAI.Chat;
using Seyal.Data;

namespace Seyal.Features.Agent.Tools;

public class GetReimbursementStatusTool(AppDbContext dbContext) : IAgentTool
{
    public string Name => "get_reimbursement_status";
    public string Description => "Checks the approval status of the user's recent reimbursement claims.";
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
                            "limit": { "type": "integer", "description": "Number of recent claims to fetch (default 5)." }
                        },
                        "additionalProperties": false
                    }
                    """u8.ToArray()));

    public async Task<AgentToolResult> ExecuteAsync(string argumentsJson,
                                                    Guid organizationId,
                                                    Guid employeeId,
                                                    CancellationToken ct)
    {
        var limit = 5;

        if (!string.IsNullOrWhiteSpace(argumentsJson))
        {
            using var doc = JsonDocument.Parse(argumentsJson);
            if (doc.RootElement.TryGetProperty("limit", out var limitEl) && limitEl.ValueKind == JsonValueKind.Number)
                limit = limitEl.GetInt32();
        }

        var claims = await dbContext.ReimbursementClaims
                                    .Include(r => r.ReimbursementComponent)
                                    .AsNoTracking()
                                    .Where(r => r.EmployeeId == employeeId)
                                    .OrderByDescending(r => r.ClaimDate)
                                    .Take(limit)
                                    .Select(r => new
                                    {
                                        claimNumber = r.ClaimNumber,
                                        date = r.ClaimDate,
                                        component = r.ReimbursementComponent.DisplayName,
                                        claimedAmount = r.ClaimedAmount,
                                        approvedAmount = r.ApprovedAmount,
                                        status = r.Status.ToString(),
                                        description = r.Description
                                    })
                                    .ToListAsync(ct);

        if (claims.Count == 0)
            return AgentToolResult.Text("You have no recent reimbursement claims.");

        return AgentToolResult.Text(JsonSerializer.Serialize(claims));
    }
}