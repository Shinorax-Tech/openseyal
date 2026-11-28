using Seyal.Domain.Constants;

namespace Seyal.Features.Identity.Permissions;

public class SystemPermissionResponse
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
}

public class GetPermissionsEndpoint : EndpointWithoutRequest<List<SystemPermissionResponse>>
{
    public override void Configure()
    {
        Get("permissions");
        Group<IdentityGroup>();
        Policies(AppPermissions.RolesManage);
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        var result = AppPermissions.Catalog.Values.Select(p => new SystemPermissionResponse
        {
            Code = p.Id,
            Name = p.Id,
            DisplayName = p.DisplayName,
            Description = p.Description
        }).ToList();

        await Send.OkAsync(result, ct);
    }
}