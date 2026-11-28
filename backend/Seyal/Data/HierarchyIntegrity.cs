using Seyal.Domain.Entities;

namespace Seyal.Data;

/// <summary>
/// A organization graph held under a transaction advisory lock; no branch filter applies to internal cycle
/// checks.
/// </summary>
public sealed class HierarchyGraph(Dictionary<Guid, Guid?> parents)
{
    public Dictionary<Guid, Guid?> Parents { get; } = parents;

    public bool WouldCycle(Guid id, Guid? parent, IReadOnlyDictionary<Guid, Guid?>? proposed = null)
    {
        var visited = new HashSet<Guid> { id };

        while (parent.HasValue)
        {
            if (!visited.Add(parent.Value))
                return true;

            parent = proposed != null && proposed.TryGetValue(parent.Value, out var replacement)
                         ? replacement
                         : Parents.GetValueOrDefault(parent.Value);
        }

        return false;
    }
}

public static class HierarchyIntegrity
{
    public static async Task<HierarchyGraph> LoadAsync(AppDbContext db, bool employees, CancellationToken ct)
    {
        if (db.Database.CurrentTransaction == null)
            throw new InvalidOperationException("Hierarchy validation requires an active transaction.");

        var cached = employees ? db.EmployeeHierarchy : db.DesignationHierarchy;

        if (cached != null)
            return cached;

        var organizationId =
            db.CurrentOrganizationId ?? throw new ApiException(403, "Hierarchy changes require a organization.");
        var domain = employees ? "employees" : "designations";
        await db.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({organizationId.ToString() + ':' + domain}, 0))",
            ct);
        var parents = employees
                          ? new()
                          : await db.Designations.AsNoTracking().TagWith("Seyal hierarchy designations")
                                    .Where(d => d.OrganizationId == organizationId)
                                    .Select(d => new { d.Id, d.ParentDesignationId })
                                    .ToDictionaryAsync(d => d.Id, d => d.ParentDesignationId, ct);
        var graph = new HierarchyGraph(parents);
        if (employees)
            db.EmployeeHierarchy = graph;
        else
            db.DesignationHierarchy = graph;

        return graph;
    }

    public static async Task<Action> PrepareAsync(AppDbContext db, CancellationToken ct)
    {
        await ValidateSupervisorsAsync(db, ct);
        Change[] employeeChanges = [];
        var designationChanges = db.ChangeTracker.Entries<Designation>()
                                   .Where(e => e.State is EntityState.Added or EntityState.Deleted ||
                                               (e.State == EntityState.Modified &&
                                                (e.Property(p => p.ParentDesignationId).IsModified ||
                                                 e.Property(p => p.DeletedAt).IsModified)))
                                   .Select(e => new Change(
                                       e.Entity.Id,
                                       e.Entity.ParentDesignationId,
                                       e.State == EntityState.Deleted || e.Entity.DeletedAt != null,
                                       e.State == EntityState.Added)).ToArray();

        // Initial unparented entities do not introduce edges or need locks (e.g. organization provisioning).
        if (db.EmployeeHierarchy == null && employeeChanges.All(c => c is { Added: true, Parent: null }))
            employeeChanges = [];
        if (db.DesignationHierarchy == null && designationChanges.All(c => c is { Added: true, Parent: null }))
            designationChanges = [];
        var pending = new List<(HierarchyGraph Graph, Change[] Changes)>();
        if (employeeChanges.Length > 0)
            pending.Add((await LoadAsync(db, true, ct), employeeChanges));
        if (designationChanges.Length > 0)
            pending.Add((await LoadAsync(db, false, ct), designationChanges));

        foreach (var (graph, changes) in pending)
        {
            var proposed = changes.Where(c => !c.Remove).ToDictionary(c => c.Id, c => c.Parent);
            var removed = changes.Where(c => c.Remove).Select(c => c.Id).ToHashSet();

            foreach (var change in changes.Where(c => !c.Remove))
            {
                if (change.Parent.HasValue &&
                    (removed.Contains(change.Parent.Value) ||
                     (!proposed.ContainsKey(change.Parent.Value) && !graph.Parents.ContainsKey(change.Parent.Value))))
                {
                    throw new ApiException(
                        400,
                        "Reporting parent must exist in this organization's active hierarchy.");
                }

                if (graph.WouldCycle(change.Id, change.Parent, proposed))
                    throw new ApiException(409, "Circular reporting hierarchy detected.");
            }
        }

        return () =>
        {
            foreach (var (graph, changes) in pending)
            {
                foreach (var change in changes)
                {
                    if (change.Remove)
                        graph.Parents.Remove(change.Id);
                    else
                        graph.Parents[change.Id] = change.Parent;
                }
            }
        };
    }

    private static async Task ValidateSupervisorsAsync(AppDbContext db, CancellationToken ct)
    {
        var changes = db.ChangeTracker.Entries<EmployeeSupervisor>()
                        .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                        .ToArray();

        if (changes.Length == 0)
            return;

        await LoadAsync(db, true, ct);
        var organizationId = db.CurrentOrganizationId!.Value;
        var nodeIds =
            changes.SelectMany(e => new[] { e.Entity.EmployeeId, e.Entity.SupervisorId }).Distinct().ToArray();

        // Both endpoints of every proposed edge seed the closure, so unsaved edges can connect
        // persisted ancestor paths without requiring the rest of the organization graph.
        var links = await db.Database.SqlQuery<SupervisorEdge>(
                        $"""
                         WITH RECURSIVE ancestors AS (
                             SELECT "Id", "EmployeeId", "SupervisorId"
                             FROM "EmployeeSupervisors"
                             WHERE "OrganizationId" = {organizationId} AND "DeletedAt" IS NULL AND "EmployeeId" = ANY({nodeIds})
                             UNION
                             SELECT link."Id", link."EmployeeId", link."SupervisorId"
                             FROM "EmployeeSupervisors" AS link
                             INNER JOIN ancestors AS ancestor ON link."EmployeeId" = ancestor."SupervisorId"
                             WHERE link."OrganizationId" = {organizationId} AND link."DeletedAt" IS NULL
                         )
                         SELECT "Id", "EmployeeId", "SupervisorId" FROM ancestors
                         """).ToListAsync(ct);
        var changedIds = changes.Select(e => e.Entity.Id).ToHashSet();
        links.RemoveAll(e => changedIds.Contains(e.Id));
        links.AddRange(
            changes.Where(e => e.State != EntityState.Deleted && e.Entity.DeletedAt == null)
                   .Select(e => new SupervisorEdge(e.Entity.Id, e.Entity.EmployeeId, e.Entity.SupervisorId)));
        var active = await db.Employees.Where(e => nodeIds.Contains(e.Id)).Select(e => e.Id).ToHashSetAsync(ct);
        active.UnionWith(
            db.ChangeTracker.Entries<Employee>().Where(e => e.State == EntityState.Added).Select(e => e.Entity.Id));
        active.ExceptWith(
            db.ChangeTracker.Entries<Employee>()
              .Where(e => e.State == EntityState.Deleted || e.Entity.DeletedAt != null).Select(e => e.Entity.Id));

        foreach (var change in changes.Where(e => e.State != EntityState.Deleted && e.Entity.DeletedAt == null))
        {
            if (!Enum.IsDefined(change.Entity.Type))
                throw new ApiException(400, "Invalid supervisor type.");
            if (change.Entity.OrganizationId != db.CurrentOrganizationId ||
                !active.Contains(change.Entity.EmployeeId) ||
                !active.Contains(change.Entity.SupervisorId))
                throw new ApiException(400, "Supervisors must belong to the active organization hierarchy.");
        }
        var nodes = links.SelectMany(e => new[] { e.EmployeeId, e.SupervisorId }).Distinct().ToArray();
        var remainingParents = nodes.ToDictionary(id => id, _ => 0);
        var children = links.ToLookup(e => e.SupervisorId, e => e.EmployeeId);
        foreach (var link in links)
            remainingParents[link.EmployeeId]++;
        var roots = new Queue<Guid>(remainingParents.Where(p => p.Value == 0).Select(p => p.Key));
        var visited = 0;

        while (roots.TryDequeue(out var root))
        {
            visited++;

            foreach (var child in children[root])
            {
                if (--remainingParents[child] == 0)
                    roots.Enqueue(child);
            }
        }

        if (visited != nodes.Length)
            throw new ApiException(409, "Circular reporting hierarchy detected.");
    }

    private sealed record SupervisorEdge(Guid Id, Guid EmployeeId, Guid SupervisorId);

    private sealed record Change(Guid Id, Guid? Parent, bool Remove, bool Added);
}