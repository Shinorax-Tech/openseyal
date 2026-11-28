using System.Text.Json;
using Seyal.Data;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;

namespace Seyal.Domain.Services.Approvals;

public sealed record ResolvedApprover(Guid EmployeeId,
                                      string Name,
                                      string? DesignationTitle,
                                      ApprovalStepSource Source,
                                      string InclusionReasons);

public sealed record ApprovalChain(string ConfigurationSnapshot, IReadOnlyList<ResolvedApprover> Approvers);

public interface IApprovalChainResolver
{
    Task<ApprovalChain> ResolveAsync(Guid employeeId,
                                     ApprovalRequestType type,
                                     CancellationToken ct,
                                     DateOnly? contextDate = null);
}

public sealed class ApprovalChainResolver(AppDbContext db) : IApprovalChainResolver
{
    public async Task<ApprovalChain> ResolveAsync(Guid employeeId,
                                                  ApprovalRequestType type,
                                                  CancellationToken ct,
                                                  DateOnly? contextDate = null)
    {
        var employee = await db.Employees.AsNoTracking()
                               .Where(e => e.Id == employeeId)
                               .Select(e => new
                               {
                                   e.Id,
                                   e.BranchId,
                                   e.DepartmentId,
                                   e.DesignationId
                               })
                               .SingleOrDefaultAsync(ct) ??
                       throw new ApiException(404, "Employee not found.");

        if (contextDate.HasValue)
        {
            var date = contextDate.Value;
            var assignment = await db.EmployeeAssignments.AsNoTracking()
                                     .Where(a => a.EmployeeId == employeeId &&
                                                 a.CancelledAt == null &&
                                                 a.EffectiveFrom <= date &&
                                                 (a.EffectiveTo == null || date < a.EffectiveTo))
                                     .Select(a => new
                                     {
                                         a.BranchId,
                                         a.DepartmentId,
                                         a.DesignationId
                                     })
                                     .SingleOrDefaultAsync(ct) ??
                             throw new ApiException(409, "No assignment covers the request attribution date.");
            employee = new
            {
                employee.Id,
                BranchId = (Guid?)assignment.BranchId,
                assignment.DepartmentId,
                assignment.DesignationId
            };
        }

        var configuration = await db.ApprovalConfigurations.AsNoTracking()
                                    .Where(c => c.RequestType == type &&
                                                (c.EmployeeId == employeeId ||
                                                 (c.EmployeeId == null &&
                                                  c.DepartmentId != null &&
                                                  c.DepartmentId == employee.DepartmentId) ||
                                                 (c.EmployeeId == null &&
                                                  c.DepartmentId == null &&
                                                  c.BranchId != null &&
                                                  c.BranchId == employee.BranchId) ||
                                                 (c.EmployeeId == null &&
                                                  c.DepartmentId == null &&
                                                  c.BranchId == null)))
                                    .OrderByDescending(c => c.EmployeeId.HasValue)
                                    .ThenByDescending(c => c.DepartmentId.HasValue)
                                    .ThenByDescending(c => c.BranchId.HasValue)
                                    .FirstOrDefaultAsync(ct) ??
                            new ApprovalConfiguration
                            {
                                OrganizationId = db.CurrentOrganizationId!.Value,
                                RequestType = type
                            };
        var reasons = new Dictionary<Guid, List<(ApprovalStepSource Source, string Reason)>>();

        void Add(Guid id, ApprovalStepSource source, string reason)
        {
            if (id == employeeId)
            {
                throw new ApiException(
                    409,
                    "An approval rule resolves to the requester. Correct the configuration.");
            }

            if (!reasons.TryGetValue(id, out var list))
                reasons[id] = list = [];

            list.Add((source, reason));
        }

        if (configuration.RequireSupervisors)
        {
            var supervisors = await db.EmployeeSupervisors.AsNoTracking()
                                      .Where(s => s.EmployeeId == employeeId &&
                                                  (configuration.SupervisorFilter == null ||
                                                   s.Type == configuration.SupervisorFilter))
                                      .Select(s => new
                                      {
                                          s.SupervisorId,
                                          s.Type
                                      })
                                      .ToListAsync(ct);

            foreach (var supervisor in supervisors)
            {
                Add(
                    supervisor.SupervisorId,
                    ApprovalStepSource.DirectSupervisor,
                    $"Direct Supervisor ({supervisor.Type})");
            }
        }

        if (configuration.RequireParentDesignation && employee.DesignationId.HasValue)
        {
            var parent = await db.Designations.Where(d => d.Id == employee.DesignationId)
                                 .Select(d => d.ParentDesignationId)
                                 .SingleAsync(ct);

            var visited = new HashSet<Guid> { employee.DesignationId.Value };
            var requiresParent = parent.HasValue;
            var resolvedParent = false;

            while (parent.HasValue)
            {
                if (!visited.Add(parent.Value))
                    throw new ApiException(409, "Circular designation hierarchy detected.");

                var currentParentId = parent.Value;
                var holders = await db.Employees.Where(e
                                          => e.Status == EmployeeStatus.Active &&
                                             e.DesignationId ==
                                             currentParentId &&
                                             e.DepartmentId == employee.DepartmentId &&
                                             e.BranchId == employee.BranchId)
                                      .Select(e => new
                                      {
                                          e.Id, e.Designation!.Title
                                      })
                                      .ToListAsync(ct);

                if (holders.Count > 0)
                {
                    foreach (var holder in holders)
                        Add(holder.Id, ApprovalStepSource.ParentDesignation, $"Parent Designation ({holder.Title})");

                    resolvedParent = true;

                    break;
                }

                parent = await db.Designations.AsNoTracking()
                                 .Where(d => d.Id ==
                                             currentParentId)
                                 .Select(d => d.ParentDesignationId)
                                 .SingleOrDefaultAsync(ct);
            }

            if (requiresParent && !resolvedParent)
            {
                throw new ApiException(
                    409,
                    "No active ancestor-designation approver is available in the department and branch. Configure an approval fallback.");
            }
        }

        foreach (var id in configuration.AdditionalApproverEmployeeIds)
            Add(id, ApprovalStepSource.ExplicitApprover, "Explicit Approver");

        var ids = reasons.Keys.ToArray();
        var people = await db.Employees.AsNoTracking()
                             .Where(e => ids.Contains(e.Id) && e.Status == EmployeeStatus.Active)
                             .Select(e => new
                             {
                                 e.Id,
                                 Name = e.User.FirstName + " " + e.User.LastName,
                                 Title = e.Designation != null ? e.Designation.Title : null
                             })
                             .ToListAsync(ct);

        if (people.Count != ids.Length)
        {
            throw new ApiException(
                409,
                "A required approver is inactive or unavailable. Correct the approval configuration.");
        }

        return new(
            JsonSerializer.Serialize(
                new
                {
                    configuration.Id,
                    configuration.RequireSupervisors,
                    configuration.SupervisorFilter,
                    configuration.RequireParentDesignation,
                    configuration.AdditionalApproverEmployeeIds
                }),
            people.OrderBy(p => p.Id)
                  .Select(p => new ResolvedApprover(
                      p.Id,
                      p.Name,
                      p.Title,
                      reasons[p.Id][0].Source,
                      string.Join(
                          "; ",
                          reasons[p.Id].Select(x => x.Reason)
                                       .Distinct())))
                  .ToArray());
    }
}