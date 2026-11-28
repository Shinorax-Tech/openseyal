using System.Linq.Expressions;
using Seyal.Domain.Entities;

namespace Seyal.Features.CoreHR.Invitations;

public sealed record InitialAssignmentInput(Guid BranchId,
                                            Guid DepartmentId,
                                            Guid DesignationId,
                                            Guid ShiftId,
                                            Guid WorkWeekProfileId);

public sealed record OnboardingSupervisorInput(Guid SupervisorId, SupervisorType Type);

public sealed record OnboardingRoleResponse(Guid RoleId,
                                            string RoleName,
                                            Guid? BranchId,
                                            Guid? DepartmentId,
                                            bool DirectReportsOnly);

public static class InvitationProjection
{
    public static readonly Expression<Func<Invitation, InvitationResponse>> Response = i => new()
    {
        Id = i.Id, Email = i.Email, FirstName = i.FirstName, LastName = i.LastName,
        BranchId = i.BranchId, BranchName = i.Branch != null ? i.Branch.Name : null,
        InitialAssignment = i.BranchId.HasValue &&
                            i.DepartmentId.HasValue &&
                            i.DesignationId.HasValue &&
                            i.ShiftId.HasValue &&
                            i.WorkWeekProfileId.HasValue
                                ? new(
                                    i.BranchId.Value,
                                    i.DepartmentId.Value,
                                    i.DesignationId.Value,
                                    i.ShiftId.Value,
                                    i.WorkWeekProfileId.Value)
                                : null,
        RoleAssignments = i.RoleAssignments.Select(r => new OnboardingRoleResponse(
            r.RoleId,
            r.Role.Name,
            r.BranchId,
            r.DepartmentId,
            r.DirectReportsOnly)).ToList(),
        Supervisors = i.Supervisors.Select(s => new OnboardingSupervisorInput(s.SupervisorId, s.Type)).ToList(),
        JoinedAt = i.JoinedAt, CustomEmployeeCode = i.CustomEmployeeCode,
        InvitedById = i.InvitedById, InvitedByName = i.InvitedBy.FirstName + " " + i.InvitedBy.LastName,
        Status = i.Status, ExpiresAt = i.ExpiresAt, CreatedAt = i.CreatedAt, AcceptedAt = i.AcceptedAt,
        RevokedAt = i.RevokedAt, DeletedAt = i.DeletedAt, ConcurrencyToken = i.xmin.ToString()
    };
}