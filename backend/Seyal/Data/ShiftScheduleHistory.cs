using System.Text.Json;
using Seyal.Domain.Entities;
using Seyal.Domain.Services;

namespace Seyal.Data;

internal static class ShiftScheduleHistory
{
    public static async Task PrepareAsync(AppDbContext db, CancellationToken ct)
    {
        var entries = db.ChangeTracker.Entries<Shift>()
                        .Where(e => e.State is EntityState.Added or EntityState.Modified).ToList();

        if (entries.Count == 0)
            return;

        var organizationIds = entries.Select(e => e.Entity.OrganizationId).Distinct().ToList();
        var zones = await db.Organizations.Where(c => organizationIds.Contains(c.Id))
                            .Select(c => new { c.Id, c.Timezone }).ToDictionaryAsync(c => c.Id, c => c.Timezone, ct);

        foreach (var entry in entries)
        {
            var shift = entry.Entity;

            if (!ShiftScheduleRules.AreValid(shift.WorkingPeriods) ||
                (shift.IsFlexibleHours && shift.WorkingPeriods.Count != 0) ||
                shift.ExpectedMinutes is < 1 or > 1440 ||
                shift.CheckoutGraceMinutes is < 0 or > 1440 ||
                shift.MaximumOpenMinutes is < 1 or > 2880)
                throw new InvalidOperationException("Invalid shift schedule configuration.");

            if (shift.WorkingPeriods.Count > 0)
            {
                // Keep legacy lateness/live-presence consumers aligned with the outer working bounds.
                shift.StartTime = shift.WorkingPeriods[0].StartTime;
                shift.EndTime = shift.WorkingPeriods[^1].EndTime;
            }

            if (entry.State == EntityState.Added)
            {
                shift.ScheduleVersions = [ShiftScheduleRules.Capture(shift, DateOnly.MinValue)];

                continue;
            }
            var original = (Shift)entry.OriginalValues.ToObject();
            var before = ShiftScheduleRules.Capture(original, DateOnly.MinValue);
            var after = ShiftScheduleRules.Capture(shift, DateOnly.MinValue);

            if (JsonSerializer.Serialize(before) == JsonSerializer.Serialize(after))
                continue;

            var zone = TimeZoneInfo.FindSystemTimeZoneById(zones[shift.OrganizationId]);
            var date = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(db.Clock.GetUtcNow(), zone).DateTime);
            var versions = shift.ScheduleVersions.ToList();
            if (versions.Count == 0)
                versions.Add(before);
            versions.RemoveAll(v => v.EffectiveFrom == date);
            versions.Add(ShiftScheduleRules.Capture(shift, date));
            shift.ScheduleVersions = versions;
        }
    }
}