using Seyal.Data;
using Seyal.Domain.Enums;

namespace Seyal.Features.CoreHR.Employees;

internal static class EmployeeCodeAvailability
{
    public static async Task<bool> IsInUseAsync(AppDbContext db, Guid employeeId, string code, CancellationToken ct)
    {
        var pattern = code.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

        return await db.Employees.AnyAsync(
                   e => e.Id != employeeId &&
                        e.EmployeeCode != null &&
                        EF.Functions.ILike(e.EmployeeCode, pattern, "\\"),
                   ct) ||
               await db.Invitations.AnyAsync(
                   i => i.Status == InvitationStatus.Pending &&
                        i.CustomEmployeeCode != null &&
                        i.CustomEmployeeCode.ToUpper() == code.ToUpper(),
                   ct);
    }
}