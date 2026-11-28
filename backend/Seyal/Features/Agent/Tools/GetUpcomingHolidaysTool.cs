using System.Text.Json;
using OpenAI.Chat;
using Seyal.Data;
using Seyal.Features.Common.Services;

namespace Seyal.Features.Agent.Tools;

public class GetUpcomingHolidaysTool(AppDbContext dbContext,
                                     ITimezoneService timezoneService,
                                     TimeProvider timeProvider) : IAgentTool
{
    public string Name => "get_upcoming_holidays";
    public string Description => "Retrieves upcoming public holidays for the user's assigned branch.";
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
                            "limit": { "type": "integer", "description": "Number of holidays to fetch (default 5)." }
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

        var employee = await dbContext.Employees
                                      .AsNoTracking()
                                      .Where(e => e.Id == employeeId)
                                      .Select(e => new { e.BranchId })
                                      .FirstOrDefaultAsync(ct);

        if (employee == null)
            return AgentToolResult.Text("Error: Employee not found.");

        var tzInfo = await timezoneService.GetEffectiveTimezoneAsync(organizationId, employee.BranchId, ct);
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(timeProvider.GetUtcNow().UtcDateTime, tzInfo);
        var today = DateOnly.FromDateTime(localNow);

        var holidays = await dbContext.PublicHolidays
                                      .AsNoTracking()
                                      .Where(h => h.Date >= today &&
                                                  (h.BranchId == null || h.BranchId == employee.BranchId))
                                      .OrderBy(h => h.Date)
                                      .Take(limit)
                                      .Select(h => new
                                      {
                                          name = h.Name,
                                          date = h.Date,
                                          type = h.Type.ToString()
                                      })
                                      .ToListAsync(ct);

        if (holidays.Count == 0)
            return AgentToolResult.Text("There are no upcoming public holidays scheduled.");

        // Return raw JSON text so the LLM weaves it into a natural response.
        return AgentToolResult.Text(JsonSerializer.Serialize(holidays));
    }
}