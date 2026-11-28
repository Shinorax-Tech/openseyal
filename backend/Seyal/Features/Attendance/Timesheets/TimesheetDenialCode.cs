using System.Text.Json.Serialization;

namespace Seyal.Features.Attendance.Timesheets;

[JsonConverter(typeof(JsonStringEnumConverter<TimesheetDenialCode>))]
public enum TimesheetDenialCode
{
    [JsonStringEnumMemberName("timesheet_edit_forbidden")]
    TimesheetEditForbidden,

    [JsonStringEnumMemberName("record_deleted")]
    RecordDeleted
}