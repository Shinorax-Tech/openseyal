using System.Globalization;
using System.Text;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.LeavePolicies;

public sealed class DownloadOshLeaveRegisterEndpoint(AppDbContext db, ICurrentUserService user)
    : Endpoint<GetOshLeaveRegisterRequest>
{
    public override void Configure()
    {
        Get("earned-coverage/form-xx/{employeeId}/{year}");
        Group<LeavePolicyGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Description(b => b.ClearDefaultProduces(204).Produces<string>(200, "text/csv").Produces(404));
    }

    public override async Task HandleAsync(GetOshLeaveRegisterRequest req, CancellationToken ct)
    {
        var row = await OshLeaveRegisterReads.Latest(db, req).FirstOrDefaultAsync(ct);

        if (row == null ||
            (row.EmployeeId != user.EmployeeId &&
             !user.CanAccess(AppPermissions.LeavesManage, row.BranchId, row.DepartmentId)))
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var form = OshLeaveRegisterReads.ReadPage(row);
        var csv = new StringBuilder();
        Append(csv, "FORM XX", form.Adolescent ? "Part II - Adolescents" : "Part I - Adults", req.Year.ToString());
        Append(csv, "Establishment", form.Establishment);
        Append(csv, "Worker", form.WorkerName);
        Append(csv, "Department", form.Department);
        Append(csv, "Father's name", form.FatherName);
        Append(
            csv,
            "Number",
            "Worker register number",
            "Entry into service",
            "Sickness and accidents",
            "Authorised leave",
            "Lockout or legal strike",
            "Involuntary unemployment",
            "Other interruptions",
            "Leave due from",
            "Leave not desired in next 12 months",
            "Leave allowed from",
            "Advance leave wages",
            "Discharge date",
            "Date and amount paid in lieu",
            "Accumulated carry-forward days",
            "Remarks");
        var number = 0;

        foreach (var item in form.Rows)
        {
            Append(
                csv,
                (++number).ToString(),
                form.WorkerRegisterNumber,
                Date(form.EnteredService),
                item.SicknessOrAccidents,
                item.AuthorisedLeave,
                item.LockoutOrLegalStrike,
                item.InvoluntaryUnemployment,
                item.OtherInterruptions,
                Date(item.LeaveDueFrom),
                item.LeaveNotDesiredNext12Months ? "Yes" : "No",
                Date(item.LeaveAllowedFrom),
                item.AdvanceWages,
                Date(item.DischargedOn),
                item.AmountPaidInLieu is { } amount ? $"{Date(item.PaidInLieuOn)} {Number(amount)}".Trim() : null,
                Number(item.AccumulatedCarryForwardDays),
                item.Remarks);
        }
        Append(csv, "Register keeper review", form.ReviewReference);
        await Send.BytesAsync(
            Encoding.UTF8.GetBytes(csv.ToString()),
            $"form-xx-{req.Year}.csv",
            "text/csv",
            cancellation: ct);
    }

    private static string? Date(DateOnly? value)
        => value?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

    private static string Number(decimal value)
        => value.ToString(CultureInfo.InvariantCulture);

    private static void Append(StringBuilder csv, params string?[] fields)
    {
        csv.AppendJoin(
            ',',
            fields.Select(value =>
            {
                var escaped = (value ?? string.Empty).Replace("\"", "\"\"");
                var trimmed = escaped.TrimStart();

                return trimmed.Length > 0 && trimmed[0] is '=' or '+' or '-' or '@'
                           ? $"\"'{escaped}\""
                           : $"\"{escaped}\"";
            }));
        csv.Append("\r\n");
    }
}