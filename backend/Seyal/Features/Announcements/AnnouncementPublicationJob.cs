using Quartz;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

[DisallowConcurrentExecution]
public sealed class AnnouncementPublicationJob(IServiceScopeFactory scopes,
                                               TimeProvider clock,
                                               ILogger<AnnouncementPublicationJob> logger) : IJob
{
    public async ValueTask Execute(IJobExecutionContext context, CancellationToken cancellationToken = default)
    {
        using var discovery = scopes.CreateScope();
        var database = discovery.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = clock.GetUtcNow().UtcDateTime;

        // Explicit cross-organization worker discovery only. All publication work retains organization filters.
        var query = database.Announcements.IgnoreQueryFilters().AsNoTracking()
                            .Where(a => a.DeletedAt == null &&
                                        a.Status == AnnouncementStatus.Scheduled &&
                                        a.ScheduledFor <= now);
        if (Guid.TryParse(context.MergedJobDataMap.GetString("OrganizationId"), out var organizationId))
            query = query.Where(a => a.OrganizationId == organizationId);
        var due = await query.OrderBy(a => a.ScheduledFor).ThenBy(a => a.Id)
                             .Select(a => new { a.Id, a.OrganizationId }).Take(100).ToListAsync(cancellationToken);

        foreach (var reference in due)
        {
            try { await ActivateAsync(reference.OrganizationId, reference.Id, cancellationToken); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Scheduled announcement {AnnouncementId} could not be activated", reference.Id);
            }
        }
    }

    public async Task ActivateAsync(Guid organizationId, Guid announcementId, CancellationToken ct)
    {
        using var scope = scopes.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        db.CurrentOrganizationId = organizationId;
        var service = scope.ServiceProvider.GetRequiredService<AnnouncementService>();
        var audience = scope.ServiceProvider.GetRequiredService<AnnouncementAudienceService>();
        var permissions = scope.ServiceProvider.GetRequiredService<IPermissionCacheService>();
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Row lock serializes activation across Quartz nodes and competes with ordinary EF writes.
        var a = await db.Announcements.FromSql(
                            $"SELECT a.*, a.xmin FROM \"Announcements\" a WHERE \"OrganizationId\" = {organizationId} AND \"Id\" = {announcementId} FOR UPDATE")
                        .Include(a => a.AudienceGroups).Include(a => a.BranchTargets).Include(a => a.DepartmentTargets)
                        .Include(a => a.DesignationTargets).SingleOrDefaultAsync(ct);

        if (a == null || a.Status != AnnouncementStatus.Scheduled || a.ScheduledFor > service.Now)
            return;

        AnnouncementPublicationFailure? failure = null;

        if (a.ExpiresAt <= service.Now)
            failure = AnnouncementPublicationFailure.Expired;
        else
        {
            var author = await db.Employees.Where(e => e.Id == a.AuthorEmployeeId).Select(e => new { e.UserId })
                                 .SingleOrDefaultAsync(ct);
            var authority = author == null
                                ? UserPermissionScope.None
                                : (await permissions.GetUserScopesAsync(organizationId, author.UserId, ct))
                                .GetValueOrDefault(AppPermissions.AnnouncementsManage, UserPermissionScope.None);

            try { await audience.ValidateAsync(AnnouncementAudienceService.Input(a), authority, ct); }
            catch (ApiException ex) when (ex.StatusCode is 400 or 403 or 404)
            {
                failure = ex.StatusCode == 403
                              ? AnnouncementPublicationFailure.AuthorityRevoked
                              : AnnouncementPublicationFailure.InvalidAudience;
            }
        }
        a.PublicationFailure = failure;

        if (failure.HasValue)
        {
            a.Status = AnnouncementStatus.Draft;
            a.ScheduledFor = null;
        }
        else
        {
            a.Status = AnnouncementStatus.Published;
            a.PublishedAt = service.Now;
            a.ScheduledFor = null;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        if (!failure.HasValue)
        {
            await new AnnouncementPublishedEvent(organizationId, a.Id).PublishAsync(
                Mode.WaitForNone,
                CancellationToken.None);
        }
    }
}