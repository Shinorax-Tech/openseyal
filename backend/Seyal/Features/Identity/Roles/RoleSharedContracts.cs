using System.Linq.Expressions;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;

namespace Seyal.Features.Identity.Roles;

[ApiResource("Roles")]
public class RoleResponse
{
    public static Expression<Func<Role, RoleResponse>> Projection { get; } = r => new()
    {
        DeletedAt = r.DeletedAt,
        Id = r.Id,
        Name = r.Name,
        IsScopedAssignable = r.IsScopedAssignable,
        IsSystemRole = r.Name == AppRoles.Admin || r.Name == AppRoles.HrManager || r.Name == AppRoles.Employee,
        Permissions = r.Permissions.Select(p => p.PermissionName).ToList(),
        ConcurrencyToken = r.xmin.ToString()
    };

    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;

    [ApiField(Label = "System Role")]
    public bool IsSystemRole { get; set; }

    public bool IsScopedAssignable { get; set; }

    public List<string> Permissions { get; set; } = [];

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;
}