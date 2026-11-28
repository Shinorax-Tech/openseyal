using System.Linq.Expressions;
using Seyal.Domain.Entities;

namespace Seyal.Features.CoreHR.Resignations.Policies;

[ApiResource("ResignationPolicies", Operations = ApiOps.Crud)]
public class ResignationPolicyResponse
{
    public Guid Id { get; set; }
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public int RequiredNoticeDays { get; set; }
    public DateTime? DeletedAt { get; set; }

    [ApiField(Ignore = true)]
    public string ConcurrencyToken { get; set; } = string.Empty;

    public static Expression<Func<ResignationPolicy, ResignationPolicyResponse>> Projection
        => p => new()
        {
            Id = p.Id, BranchId = p.BranchId, BranchName = p.Branch == null ? null : p.Branch.Name,
            RequiredNoticeDays = p.RequiredNoticeDays, DeletedAt = p.DeletedAt, ConcurrencyToken = p.xmin.ToString()
        };
}