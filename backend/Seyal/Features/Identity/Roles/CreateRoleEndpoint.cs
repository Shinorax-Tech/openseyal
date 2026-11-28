using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Identity.Roles;

public class CreateRoleRequest
{
    public string Name { get; set; } = string.Empty;
    public bool IsScopedAssignable { get; set; }
    public List<string> Permissions { get; set; } = [];
}

public class CreateRoleValidator : Validator<CreateRoleRequest>
{
    public CreateRoleValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Role name is required.")
            .MaximumLength(256).WithMessage("Role name cannot exceed 256 characters.");

        RuleFor(x => x.Permissions)
            .Must(BeValidPermissions).WithMessage("One or more permissions provided are invalid.");
    }

    private bool BeValidPermissions(List<string>? permissions)
    {
        if (permissions == null || permissions.Count == 0)
            return true;

        return permissions.All(p => AppPermissions.All.Contains(p));
    }
}

public class CreateRoleEndpoint(AppDbContext dbContext,
                                ICurrentUserService currentUser)
    : Endpoint<CreateRoleRequest, RoleResponse>
{
    public override void Configure()
    {
        Description(b => b.ClearDefaultProduces(200).Produces<RoleResponse>(201));
        Post("roles");
        Group<IdentityGroup>();
        ClaimsAll("seyal_user_id", "organization_id");
        Definition.RequirePermission(AppPermissions.RolesManage, true);
    }

    public override async Task HandleAsync(CreateRoleRequest req, CancellationToken ct)
    {
        var duplicateExists = await dbContext.Roles
                                             .AnyAsync(r => EF.Functions.ILike(r.Name, req.Name), ct);

        if (duplicateExists)
            throw new ApiException(400, "A role with this name already exists.", "Name");

        var role = new Role
        {
            OrganizationId = currentUser.OrganizationId!.Value,
            Name = req.Name,
            IsScopedAssignable = req.IsScopedAssignable,
            Permissions = req.Permissions
                             .Distinct()
                             .Select(p => new RolePermission { PermissionName = p })
                             .ToList()
        };

        dbContext.Roles.Add(role);
        await dbContext.SaveChangesAsync(ct);

        var responseDto = await dbContext.Roles.AsNoTracking()
                                         .Where(e => e.Id == role.Id)
                                         .Select(RoleResponse.Projection)
                                         .SingleAsync(ct);

        await Send.CreatedAtAsync<GetRoleEndpoint>(new { id = role.Id }, responseDto, cancellation: ct);
    }
}