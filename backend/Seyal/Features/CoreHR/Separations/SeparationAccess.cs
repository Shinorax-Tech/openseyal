using System.Security.Claims;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Separations;

internal static class SeparationAccess
{
    public const string ManagementPermission = AppPermissions.EmployeesManage;

    public static IQueryable<EmployeeSeparation> Managed(this IQueryable<EmployeeSeparation> query,
                                                         ICurrentUserService user)
        => query.AuthorizeScope(user, ManagementPermission);

    public static async Task PopulateAsync(AppDbContext db,
                                           ICurrentUserService user,
                                           ClaimsPrincipal principal,
                                           IEnumerable<SeparationResponse> responses,
                                           CancellationToken ct)
    {
        var rows = responses.ToList();

        if (rows.Count == 0)
            return;

        var ids = rows.Select(r => r.Id).ToArray();
        var editable = await db.EmployeeSeparations.Managed(user).Where(s => ids.Contains(s.Id))
                               .Select(s => s.Id).ToHashSetAsync(ct);
        var manager = principal.HasClaim("permissions", ManagementPermission);

        foreach (var row in rows)
        {
            row.EditDenialReason = RecordActionRules.Active(row.DeletedAt, manager, editable.Contains(row.Id));
            row.CanEdit = row.EditDenialReason == null;
        }
    }
}