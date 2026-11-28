using System.Globalization;
using System.Text.Json;
using OpenAI.Chat;
using Seyal.Domain.Enums;

namespace Seyal.Features.Agent.Tools;

public class DraftManualPunchCorrectionTool : IAgentTool
{
    public string Name => "draft_manual_punch_correction";

    public string Description
        => "Drafts a self-service attendance regularization for POST attendance/regularizations/me. Uses full branch-local timestamps without offsets; approval and branch policy checks apply.";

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
                        "sessionId": { "type": ["string", "null"], "description": "Existing session UUID when correcting a punch; null for a missing session" },
                        "date": { "type": "string", "description": "Punch date, YYYY-MM-DD" },
                        "checkIn": { "type": "string", "description": "Required full branch-local timestamp, YYYY-MM-DDTHH:mm:ss, without offset" },
                        "checkOut": { "type": ["string", "null"], "description": "Full branch-local timestamp without offset, or null for an open session" },
                        "reasonType": { "type": "string", "enum": ["ForgotToPunch", "TechnicalGlitch", "WrongPunchTime", "OnDutyOutdoor", "Other"] },
                        "reason": { "type": "string", "description": "Reason for the correction, at most 2000 characters" }
                      },
                      "required": ["date", "checkIn", "reasonType", "reason"],
                      "additionalProperties": false
                    }
                    """u8.ToArray()));

    public Task<AgentToolResult> ExecuteAsync(string argumentsJson,
                                              Guid organizationId,
                                              Guid employeeId,
                                              CancellationToken ct)
    {
        try
        {
            using var doc = JsonDocument.Parse(argumentsJson);
            var root = doc.RootElement;
            var dateText = root.GetProperty("date").GetString();

            if (!DateOnly.TryParseExact(
                    dateText,
                    "yyyy-MM-dd",
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.None,
                    out var date))
                return ErrorAsync("Invalid date format. Must be YYYY-MM-DD.");
            if (!TryLocal(root.GetProperty("checkIn").GetString(), out var checkIn) ||
                DateOnly.FromDateTime(checkIn) != date)
                return ErrorAsync("CheckIn must be a full branch-local timestamp on Date without an offset.");

            DateTime? checkOut = null;

            if (root.TryGetProperty("checkOut", out var outElement) && outElement.ValueKind != JsonValueKind.Null)
            {
                if (!TryLocal(outElement.GetString(), out var value) || value <= checkIn)
                    return ErrorAsync("CheckOut must be a branch-local timestamp after CheckIn.");

                checkOut = value;
            }
            Guid? sessionId = null;

            if (root.TryGetProperty("sessionId", out var sessionElement) &&
                sessionElement.ValueKind != JsonValueKind.Null)
            {
                if (!Guid.TryParse(sessionElement.GetString(), out var id) || id == Guid.Empty)
                    return ErrorAsync("Invalid sessionId.");

                sessionId = id;
            }

            if (!Enum.TryParse<RegularizationReasonType>(
                    root.GetProperty("reasonType").GetString(),
                    out var reasonType) ||
                !Enum.IsDefined(reasonType))
                return ErrorAsync("Invalid reasonType.");

            var reason = root.GetProperty("reason").GetString();

            if (string.IsNullOrWhiteSpace(reason) || reason.Length > 2000)
                return ErrorAsync("Reason is required and cannot exceed 2000 characters.");

            return Task.FromResult(
                AgentToolResult.Widget(
                    new { sessionId, date, checkIn, checkOut, reasonType = reasonType.ToString(), reason }));
        }
        catch (Exception ex) when (ex is JsonException or
                                         KeyNotFoundException or
                                         InvalidOperationException or
                                         FormatException)
        {
            return ErrorAsync("Invalid regularization payload. Supply date, checkIn, reasonType, and reason.");
        }
    }

    private static bool TryLocal(string? value, out DateTime time)
        => DateTime.TryParseExact(
            value,
            ["yyyy-MM-dd'T'HH:mm:ss", "yyyy-MM-dd'T'HH:mm:ss.FFFFFFF", "yyyy-MM-dd'T'HH:mm"],
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out time);

    private static Task<AgentToolResult> ErrorAsync(string message)
        => Task.FromResult(AgentToolResult.Text("Error: " + message));
}