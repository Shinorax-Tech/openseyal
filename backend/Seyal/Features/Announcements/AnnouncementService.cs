using Npgsql;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Announcements;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Services;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Announcements;

public sealed class AnnouncementService(AppDbContext db,
                                        AnnouncementAudienceService audience,
                                        TimeProvider clock,
                                        IStorageService storage,
                                        InboxRealtime inboxRealtime)
{
    public DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<Announcement> FindManagedAsync(Guid id, ICurrentUserService user, CancellationToken ct)
        => await audience.Managed(user).Include(a => a.AudienceGroups).Include(a => a.BranchTargets)
                         .Include(a => a.DepartmentTargets)
                         .Include(a => a.DesignationTargets)
                         .SingleOrDefaultAsync(a => a.Id == id, ct) ??
           throw new ApiException(404, "Announcement not found.");

    public static void Match(BaseEntity entity, string header)
    {
        if (!ConcurrencyTokenHelper.TryParseHeader(header, out var token))
            throw new ApiException(400, "Invalid If-Match token.");
        if (entity.xmin != token)
            throw new ApiException(412, "The resource changed. Refresh and retry.");
    }

    public static void ValidateContent(AnnouncementInput input, DateTime now)
    {
        if (string.IsNullOrWhiteSpace(input.Title) ||
            input.Title.Length > 256 ||
            string.IsNullOrWhiteSpace(input.Content) ||
            input.Content.Length > 10000 ||
            !Enum.IsDefined(input.Priority))
        {
            throw new ApiException(
                400,
                "Title (1–256 characters), Markdown content (1–10000 characters), and a valid priority are required.");
        }

        foreach (var date in new[] { input.PinnedUntil, input.ExpiresAt, input.ScheduledFor })
        {
            if (date.HasValue && date.Value.Kind != DateTimeKind.Utc)
                throw new ApiException(400, "Announcement timestamps must be UTC.");
        }

        if (input.ExpiresAt <= (input.ScheduledFor ?? now))
            throw new ApiException(400, "Expiry must follow publication or the scheduled time.");
        if (input.ScheduledFor.HasValue && input.ScheduledFor <= now)
            throw new ApiException(400, "ScheduledFor must be in the future.");
    }

    public async Task<Announcement> CreateAsync(AnnouncementInput input, ICurrentUserService user, CancellationToken ct)
    {
        ValidateContent(input, Now);
        await audience.ValidateAsync(input, user.GetScope(AppPermissions.AnnouncementsManage), ct);

        if (!await db.Employees.AnyAsync(e => e.Id == user.EmployeeId, ct))
            throw new ApiException(403, "An active employee identity is required.");

        var a = new Announcement
            { OrganizationId = user.OrganizationId!.Value, AuthorEmployeeId = user.EmployeeId!.Value };
        Apply(a, input);
        db.Announcements.Add(a);
        await db.SaveChangesAsync(ct);

        return a;
    }

    public async Task<Announcement> UpdateAsync(Guid id,
                                                string token,
                                                AnnouncementInput input,
                                                ICurrentUserService user,
                                                CancellationToken ct)
    {
        var a = await FindManagedAsync(id, user, ct);
        Match(a, token);

        if (a.Status == AnnouncementStatus.Archived)
            throw new ApiException(409, "Archived announcements cannot be edited.");

        ValidateContent(input, Now);
        await audience.ValidateAsync(input, user.GetScope(AppPermissions.AnnouncementsManage), ct);

        if (a.Status == AnnouncementStatus.Published)
        {
            var current = AnnouncementAudienceService.Input(a);

            if (input.RequiresAcknowledgment != a.RequiresAcknowledgment ||
                !AnnouncementAudienceService.Equivalent(input, current) ||
                input.ScheduledFor != null)
                throw new ApiException(409, "Published audience and acknowledgment requirements are frozen.");
        }

        if (a.Status == AnnouncementStatus.Scheduled && input.ScheduledFor == null)
            throw new ApiException(400, "Scheduled announcements require ScheduledFor.");

        Apply(a, input);

        // Target-only edits must also advance the parent token.
        db.Entry(a).Property(x => x.UpdatedAt).IsModified = true;
        db.Entry(a).Property(x => x.xmin).OriginalValue = a.xmin;
        await db.SaveChangesAsync(ct);

        return a;
    }

    private void Apply(Announcement a, AnnouncementInput input)
    {
        a.Title = input.Title.Trim();
        a.Content = input.Content;
        a.Priority = input.Priority;
        a.PinnedUntil = input.PinnedUntil;
        a.ExpiresAt = input.ExpiresAt;
        a.ScheduledFor = input.ScheduledFor;
        a.RequiresAcknowledgment = input.RequiresAcknowledgment;
        var audienceChanged = !AnnouncementAudienceService.Equivalent(input, AnnouncementAudienceService.Input(a));
        a.TargetAllEmployees = input.TargetAllEmployees;
        a.PublicationFailure = null;

        if (!audienceChanged)
            return;

        db.AnnouncementBranchTargets.RemoveRange(a.BranchTargets);
        db.AnnouncementDepartmentTargets.RemoveRange(a.DepartmentTargets);
        db.AnnouncementDesignationTargets.RemoveRange(a.DesignationTargets);
        db.AnnouncementAudienceGroups.RemoveRange(a.AudienceGroups);
        a.BranchTargets.Clear();
        a.DepartmentTargets.Clear();
        a.DesignationTargets.Clear();
        a.AudienceGroups.Clear();

        for (var position = 0; position < input.AudienceGroups.Length; position++)
        {
            var source = input.AudienceGroups[position];
            var group = new AnnouncementAudienceGroup
            {
                OrganizationId = a.OrganizationId, AnnouncementId = a.Id,
                TargetSubordinatesOnly = source.TargetSubordinatesOnly, Position = position
            };
            a.AudienceGroups.Add(group);
            db.AnnouncementAudienceGroups.Add(group);

            foreach (var id in source.BranchIds.Distinct())
            {
                var target = new AnnouncementBranchTarget
                {
                    OrganizationId = a.OrganizationId, AnnouncementId = a.Id, AudienceGroupId = group.Id, BranchId = id
                };
                a.BranchTargets.Add(target);
                group.BranchTargets.Add(target);
                db.AnnouncementBranchTargets.Add(target);
            }

            foreach (var id in source.DepartmentIds.Distinct())
            {
                var target = new AnnouncementDepartmentTarget
                {
                    OrganizationId = a.OrganizationId, AnnouncementId = a.Id, AudienceGroupId = group.Id,
                    DepartmentId = id
                };
                a.DepartmentTargets.Add(target);
                group.DepartmentTargets.Add(target);
                db.AnnouncementDepartmentTargets.Add(target);
            }

            foreach (var id in source.DesignationIds.Distinct())
            {
                var target = new AnnouncementDesignationTarget
                {
                    OrganizationId = a.OrganizationId, AnnouncementId = a.Id, AudienceGroupId = group.Id,
                    DesignationId = id
                };
                a.DesignationTargets.Add(target);
                group.DesignationTargets.Add(target);
                db.AnnouncementDesignationTargets.Add(target);
            }
        }
    }

    public async Task<Announcement> TransitionAsync(Guid id,
                                                    string token,
                                                    string action,
                                                    DateTime? scheduledFor,
                                                    ICurrentUserService user,
                                                    CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(id, ct);
        var a = await FindManagedAsync(id, user, ct);
        Match(a, token);

        switch (action)
        {
            case "publish":
                if (a.Status != AnnouncementStatus.Draft)
                    throw new ApiException(409, "Only drafts can be published.");

                await audience.ValidateAsync(
                    AnnouncementAudienceService.Input(a),
                    user.GetScope(AppPermissions.AnnouncementsManage),
                    ct);

                if (scheduledFor.HasValue && (scheduledFor.Value.Kind != DateTimeKind.Utc || scheduledFor <= Now))
                    throw new ApiException(400, "ScheduledFor must be a future UTC timestamp.");
                if (a.ExpiresAt <= (scheduledFor ?? Now))
                    throw new ApiException(400, "Expiry must follow publication.");

                a.PublicationFailure = null;
                a.ScheduledFor = scheduledFor;
                a.Status = scheduledFor.HasValue ? AnnouncementStatus.Scheduled : AnnouncementStatus.Published;
                if (a.Status == AnnouncementStatus.Published)
                    a.PublishedAt = Now;

                break;
            case "cancel-schedule":
                if (a.Status != AnnouncementStatus.Scheduled)
                    throw new ApiException(409, "The announcement is not scheduled.");

                a.Status = AnnouncementStatus.Draft;
                a.ScheduledFor = null;

                break;
            case "archive":
                if (a.Status is not (AnnouncementStatus.Published or AnnouncementStatus.Scheduled))
                    throw new ApiException(409, "Only published or scheduled announcements can be archived.");

                a.Status = AnnouncementStatus.Archived;

                break;
            case "delete":
                if (a.Status is not (AnnouncementStatus.Draft or AnnouncementStatus.Archived))
                    throw new ApiException(409, "Archive the announcement before deleting it.");

                db.Announcements.Remove(a);

                break;
            default:
                throw new InvalidOperationException("Unknown announcement action.");
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        if (action == "publish" && a.Status == AnnouncementStatus.Published)
        {
            await new AnnouncementPublishedEvent(a.OrganizationId, a.Id).PublishAsync(
                Mode.WaitForNone,
                CancellationToken.None);
        }

        return a;
    }

    public Task LockAsync(Guid id, CancellationToken ct)
        => LockAsync(db, id, ct);

    internal static Task LockAsync(AppDbContext db, Guid id, CancellationToken ct)
        => db.Database.ExecuteSqlAsync(
            $"SELECT pg_advisory_xact_lock(hashtextextended({"announcement:" + db.CurrentOrganizationId + ":" + id}, 0))",
            ct);

    public async Task<AnnouncementReceipt> ReceiptAsync(Guid id,
                                                        string token,
                                                        bool acknowledge,
                                                        Guid employeeId,
                                                        CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await LockAsync(id, ct);
        var visible = await audience.FeedAsync(employeeId, Now, ct);
        var a = await visible.SingleOrDefaultAsync(a => a.Id == id, ct) ??
                throw new ApiException(404, "Announcement not found.");

        if (acknowledge && !a.RequiresAcknowledgment)
            throw new ApiException(409, "Acknowledgment is not required.");

        var r = await db.AnnouncementReceipts.SingleOrDefaultAsync(
                    r => r.AnnouncementId == id && r.EmployeeId == employeeId,
                    ct);
        Match(r is null ? a : r, token);

        if (r == null)
        {
            r = new() { OrganizationId = a.OrganizationId, AnnouncementId = id, EmployeeId = employeeId };
            db.AnnouncementReceipts.Add(r);
        }
        r.ReadAt ??= Now;
        if (acknowledge)
            r.AcknowledgedAt ??= Now;

        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException
                                           {
                                               SqlState: PostgresErrorCodes.UniqueViolation
                                           })
        {
            throw new ApiException(412, "The receipt changed. Refresh and retry.");
        }
        var now = Now;
        var inboxUpdated = await db.InAppNotifications
                                   .Where(n => n.EmployeeId == employeeId &&
                                               n.EntityType == "Announcement" &&
                                               n.EntityId == id &&
                                               (n.ReadAt == null || n.SeenAt == null))
                                   .ExecuteUpdateAsync(
                                       setters => setters
                                                  .SetProperty(n => n.ReadAt, n => n.ReadAt ?? now)
                                                  .SetProperty(n => n.SeenAt, n => n.SeenAt ?? now)
                                                  .SetProperty(n => n.UpdatedAt, now),
                                       ct);
        await tx.CommitAsync(ct);

        if (inboxUpdated > 0)
            await inboxRealtime.PublishAsync(a.OrganizationId, employeeId, "inbox.synced");

        return r;
    }

    public async Task EnrichAsync(IEnumerable<AnnouncementResponse> responses,
                                  ICurrentUserService user,
                                  bool management,
                                  CancellationToken ct)
    {
        var rows = responses.ToArray();
        var ids = rows.Select(a => a.AuthorEmployeeId).Distinct().ToArray();
        var authors = await db.Employees.IgnoreQueryFilters(["SoftDelete"]).Where(e => ids.Contains(e.Id))
                              .Select(e => new
                              {
                                  e.Id,
                                  Name = e.User.FirstName + " " + e.User.LastName,
                                  e.BranchId,
                                  BranchName = e.Branch != null ? e.Branch.Name : null,
                                  e.DepartmentId,
                                  DepartmentName = e.Department != null ? e.Department.Name : null,
                                  e.DesignationId,
                                  DesignationName = e.Designation != null ? e.Designation.Title : null,
                                  ImageKey = e.ProfileImage != null && e.ProfileImage.DeletedAt == null
                                                 ? e.ProfileImage.ObjectKey
                                                 : null
                              }).ToDictionaryAsync(e => e.Id, ct);
        var groups = rows.SelectMany(a => a.AudienceGroups).ToArray();
        var branchIds = groups.SelectMany(g => g.BranchTargets).Select(t => t.Id).Distinct().ToArray();
        var departmentIds = groups.SelectMany(g => g.DepartmentTargets).Select(t => t.Id).Distinct().ToArray();
        var designationIds = groups.SelectMany(g => g.DesignationTargets).Select(t => t.Id).Distinct().ToArray();
        var branchNames = await db.Branches.IgnoreQueryFilters(["SoftDelete"]).Where(b => branchIds.Contains(b.Id))
                                  .ToDictionaryAsync(b => b.Id, b => b.Name, ct);
        var departments = await db.Departments.IgnoreQueryFilters(["SoftDelete"])
                                  .Where(d => departmentIds.Contains(d.Id))
                                  .Select(d => new { d.Id, d.Name, BranchName = d.Branch.Name })
                                  .ToDictionaryAsync(d => d.Id, ct);
        var designations = await db.Designations.IgnoreQueryFilters(["SoftDelete"])
                                   .Where(d => designationIds.Contains(d.Id))
                                   .Select(d => new
                                   {
                                       d.Id, Name = d.Title, DepartmentName = d.Department.Name,
                                       BranchName = d.Department.Branch.Name
                                   })
                                   .ToDictionaryAsync(d => d.Id, ct);

        foreach (var a in rows)
        {
            var author = authors.GetValueOrDefault(a.AuthorEmployeeId);
            a.AuthorName = author?.Name ?? "";
            a.AuthorProfileImageUrl = storage.GetPublicUrl(author?.ImageKey);
            a.AuthorBranchId = author?.BranchId;
            a.AuthorBranchName = author?.BranchName;
            a.AuthorDepartmentId = author?.DepartmentId;
            a.AuthorDepartmentName = author?.DepartmentName;
            a.AuthorDesignationId = author?.DesignationId;
            a.AuthorDesignationName = author?.DesignationName;
            a.AudienceGroups = a.AudienceGroups.Select(g => g with
            {
                BranchTargets = g.BranchTargets.Select(t => t with { Name = branchNames.GetValueOrDefault(t.Id) })
                                 .ToArray(),
                DepartmentTargets = g.DepartmentTargets.Select(t => t with
                {
                    Name = departments.GetValueOrDefault(t.Id)?.Name,
                    BranchName = departments.GetValueOrDefault(t.Id)?.BranchName
                }).ToArray(),
                DesignationTargets = g.DesignationTargets.Select(t => t with
                {
                    Name = designations.GetValueOrDefault(t.Id)?.Name,
                    BranchName = designations.GetValueOrDefault(t.Id)?.BranchName,
                    DepartmentName = designations.GetValueOrDefault(t.Id)?.DepartmentName
                }).ToArray()
            }).ToArray();

            if (management)
            {
                a.Capabilities = new(
                    a.Status != AnnouncementStatus.Archived,
                    a.Status == AnnouncementStatus.Draft,
                    a.Status == AnnouncementStatus.Scheduled,
                    a.Status is AnnouncementStatus.Published or AnnouncementStatus.Scheduled,
                    a.Status is AnnouncementStatus.Draft or AnnouncementStatus.Archived,
                    true);
            }
            else
            {
                a.Capabilities = new(
                    false,
                    false,
                    false,
                    false,
                    false,
                    false,
                    !a.IsRead,
                    a.RequiresAcknowledgment && !a.IsAcknowledged);
            }
        }
    }
}