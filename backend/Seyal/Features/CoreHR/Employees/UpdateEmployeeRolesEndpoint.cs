using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Employees;

public class UpdateEmployeeRolesRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public List<RoleAssignmentInput> Assignments { get; set; } = [];
}

public class UpdateEmployeeRolesEndpoint(RoleAssignmentService assignments,
                                         AppDbContext db,
                                         IEmployeeAssignmentService history,
                                         IStorageService storageService,
                                         ICurrentUserService user)
    : Endpoint<UpdateEmployeeRolesRequest, EmployeeResponse>
{
    public override void Configure()
    {
        Patch("employees/{id}/roles");
        Group<CoreHRGroup>();
        Definition.AnyPermission(AppPermissions.RolesManage, AppPermissions.RoleAssignmentsManage);
        ClaimsAll("seyal_user_id", "organization_id");
    }

    public override async Task HandleAsync(UpdateEmployeeRolesRequest req, CancellationToken ct)
    {
        var employee = await assignments.ReplaceAsync(req.Id, req.IfMatch, req.Assignments, ct);
        var response = await TransferRules.EmployeeResponseAsync(
                           db,
                           history,
                           employee,
                           ct,
                           storageService.PublicCdnPrefix,
                           user);
        await Send.OkAsync(response, ct);
    }
}

public sealed class UpdateEmployeeRolesMapper : Mapper<UpdateEmployeeRolesRequest, EmployeeResponse, UserRole>
{
    public UserRole ToUserRole(Guid userId, Guid roleId, Guid organizationId)
        => new()
        {
            UserId = userId,
            RoleId = roleId,
            OrganizationId = organizationId
        };
}