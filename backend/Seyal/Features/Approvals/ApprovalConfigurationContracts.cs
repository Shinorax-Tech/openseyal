using System.Linq.Expressions;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Approvals;

public class ApprovalConfigurationInput
{
    public ApprovalRequestType RequestType { get; set; }
    public Guid? EmployeeId { get; set; }
    public Guid? DepartmentId { get; set; }
    public Guid? BranchId { get; set; }
    public bool RequireSupervisors { get; set; } = true;
    public SupervisorType? SupervisorFilter { get; set; }
    public bool RequireParentDesignation { get; set; } = true;
    public List<Guid> AdditionalApproverEmployeeIds { get; set; } = [];
}

public class ApprovalConfigurationResponse : ApprovalConfigurationInput
{
    public DateTime? DeletedAt { get; set; }
    public Guid Id { get; set; }
    public string ConcurrencyToken { get; set; } = "";
    public bool CanEdit { get; set; }
    public bool CanDelete { get; set; }

    /// <summary>Stable authorization denial code; null when editing is allowed.</summary>
    public ApprovalConfigurationDenialCode? EditDenialReason { get; set; }

    /// <summary>Stable authorization denial code; null when deletion is allowed.</summary>
    public ApprovalConfigurationDenialCode? DeleteDenialReason { get; set; }
}

public class ApprovalConfigurationIdRequest
{
    public Guid Id { get; set; }
}

internal static class ApprovalConfigurationAccess
{
    internal static readonly Expression<Func<ApprovalConfiguration, ApprovalConfigurationResponse>> Projection = c
        => new()
        {
            DeletedAt = c.DeletedAt, Id = c.Id, RequestType = c.RequestType, EmployeeId = c.EmployeeId,
            DepartmentId = c.DepartmentId,
            BranchId = c.BranchId,
            RequireSupervisors = c.RequireSupervisors, SupervisorFilter = c.SupervisorFilter,
            RequireParentDesignation = c.RequireParentDesignation,
            AdditionalApproverEmployeeIds = c.AdditionalApproverEmployeeIds, ConcurrencyToken = c.xmin.ToString()
        };

    public static IQueryable<ApprovalConfiguration> Visible(AppDbContext db, ICurrentUserService user)
    {
        var scope = user.GetScope(AppPermissions.ApprovalsManage);

        if (scope.IsGlobal)
            return db.ApprovalConfigurations;

        var branches = scope.AllowedBranchIds.ToArray();
        var departments = scope.AllowedDepartmentIds.ToArray();

        return db.ApprovalConfigurations.Where(c =>
            (c.EmployeeId == null && c.DepartmentId == null && c.BranchId == null && scope.HasAny) ||
            (c.BranchId.HasValue && branches.Contains(c.BranchId.Value)) ||
            (c.DepartmentId.HasValue &&
             (departments.Contains(c.DepartmentId.Value) || branches.Contains(c.Department!.BranchId))) ||
            (c.Employee != null &&
             ((c.Employee.BranchId.HasValue && branches.Contains(c.Employee.BranchId.Value)) ||
              (c.Employee.DepartmentId.HasValue && departments.Contains(c.Employee.DepartmentId.Value)) ||
              (scope.AllowsDirectReportsOnly && c.Employee.Supervisors.Any(s => s.SupervisorId == user.EmployeeId)))));
    }

    public static async Task RequireAsync(AppDbContext db,
                                          ICurrentUserService user,
                                          ApprovalConfiguration c,
                                          CancellationToken ct)
    {
        var target = new ConfigurationScope(c.EmployeeId, c.DepartmentId, c.BranchId);
        var authorization = await ApprovalConfigurationAuthorization.LoadAsync(db, user, [target], ct);
        var denial = authorization.DenialReason(target);

        if (denial == ApprovalConfigurationDenialCode.InvalidEmployee)
            throw new ApiException(400, "Invalid employee.");
        if (denial == ApprovalConfigurationDenialCode.InvalidDepartment)
            throw new ApiException(400, "Invalid department.");
        if (denial != null)
            throw new ApiException(403, "Approval configuration is outside your management scope.");
    }

    public static async Task ApplyAsync(AppDbContext db,
                                        ICurrentUserService user,
                                        ApprovalConfiguration c,
                                        ApprovalConfigurationInput input,
                                        CancellationToken ct)
    {
        if (!Enum.IsDefined(input.RequestType) ||
            (input.SupervisorFilter.HasValue && !Enum.IsDefined(input.SupervisorFilter.Value)) ||
            new[] { input.EmployeeId, input.DepartmentId, input.BranchId }.Count(x => x.HasValue) > 1 ||
            new[] { input.EmployeeId, input.DepartmentId, input.BranchId }.Any(x => x == Guid.Empty) ||
            input.AdditionalApproverEmployeeIds.Contains(Guid.Empty) ||
            input.AdditionalApproverEmployeeIds.Distinct().Count() != input.AdditionalApproverEmployeeIds.Count)
            throw new ApiException(400, "Supply one valid scope and distinct valid approver IDs.");

        var ids = input.AdditionalApproverEmployeeIds;

        if (await db.Employees.CountAsync(e => ids.Contains(e.Id) && e.Status == EmployeeStatus.Active, ct) !=
            ids.Count)
            throw new ApiException(400, "Explicit approvers must be active employees in this organization.");
        if (input.BranchId.HasValue && !await db.Branches.AnyAsync(b => b.Id == input.BranchId, ct))
            throw new ApiException(400, "Invalid branch.");

        c.RequestType = input.RequestType;
        c.EmployeeId = input.EmployeeId;
        c.DepartmentId = input.DepartmentId;
        c.BranchId = input.BranchId;
        c.RequireSupervisors = input.RequireSupervisors;
        c.SupervisorFilter = input.SupervisorFilter;
        c.RequireParentDesignation = input.RequireParentDesignation;
        c.AdditionalApproverEmployeeIds = ids.ToList();
        await RequireAsync(db, user, c, ct);

        if (await db.ApprovalConfigurations.AnyAsync(
                other => other.Id != c.Id &&
                         other.RequestType == c.RequestType &&
                         other.EmployeeId == c.EmployeeId &&
                         other.DepartmentId == c.DepartmentId &&
                         other.BranchId == c.BranchId,
                ct))
        {
            throw new ApiException(
                409,
                "An active configuration already exists for this request type and scope.");
        }
    }
}