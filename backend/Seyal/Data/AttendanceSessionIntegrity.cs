using Seyal.Domain.Entities;

namespace Seyal.Data;

/// <summary>Check the final session set after acquiring employee locks, including restore and worker writes.</summary>
internal static class AttendanceSessionIntegrity
{
    public static async Task ValidateAsync(AppDbContext db, CancellationToken ct)
    {
        var changes = db.ChangeTracker.Entries<AttendanceSession>()
                        .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
                        .ToArray();

        foreach (var group in changes.GroupBy(e => new { e.Entity.OrganizationId, e.Entity.EmployeeId }))
        {
            var active = group.Where(e => e.State != EntityState.Deleted && e.Entity.DeletedAt == null)
                              .Select(e => e.Entity).ToArray();

            if (active.Length == 0)
                continue;

            var ids = group.Select(e => e.Entity.Id).ToArray();
            var first = active.Min(s => s.CheckIn);
            var last = active.Any(s => s.CheckOut == null) ? null : active.Max(s => s.CheckOut);

            // Fetch only intervals intersecting the changed window; historical attendance can be large.
            var persisted = await db.AttendanceSessions.AsNoTracking()
                                    .Where(s => s.OrganizationId == group.Key.OrganizationId &&
                                                s.EmployeeId == group.Key.EmployeeId &&
                                                !ids.Contains(s.Id) &&
                                                (last == null || s.CheckIn < last) &&
                                                (s.CheckOut == null || s.CheckOut > first))
                                    .Select(s => new { s.Id, s.CheckIn, s.CheckOut }).ToListAsync(ct);

            foreach (var session in active)
            {
                if (session.CheckOut <= session.CheckIn)
                    throw new ApiException(409, "CheckOut must follow CheckIn.");
                if (persisted.Any(s => (session.CheckOut == null || s.CheckIn < session.CheckOut) &&
                                       (s.CheckOut == null || s.CheckOut > session.CheckIn)) ||
                    active.Any(s => s.Id != session.Id &&
                                    (session.CheckOut == null || s.CheckIn < session.CheckOut) &&
                                    (s.CheckOut == null || s.CheckOut > session.CheckIn)))
                    throw new ApiException(409, "Attendance sessions cannot overlap.");
            }
        }
    }
}