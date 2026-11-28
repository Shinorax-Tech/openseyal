using System.Linq.Expressions;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Announcements;
using Seyal.Domain.Enums;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Announcements;

public sealed class AnnouncementAudienceService(AppDbContext db)
{
    public const int MaxTargetsPerDimension = 1000;

    public const int MaxAudienceGroups = 20;

    // UNION, rather than UNION ALL, bounds traversal even if legacy data contains a cycle.
    public async Task<Guid[]> AncestorsAsync(Guid employeeId, CancellationToken ct)
    {
        var organizationId = db.CurrentOrganizationId ?? throw new ApiException(403, "A organization is required.");

        return await db.Database.SqlQuery<Guid>(
                   $"""
                    WITH RECURSIVE ancestors AS (
                        SELECT s."SupervisorId" AS "Value" FROM "EmployeeSupervisors" s
                        JOIN "Employees" e ON e."Id" = s."SupervisorId" AND e."OrganizationId" = s."OrganizationId"
                        WHERE s."OrganizationId" = {organizationId} AND s."EmployeeId" = {employeeId}
                          AND s."DeletedAt" IS NULL AND e."DeletedAt" IS NULL
                        UNION
                        SELECT s."SupervisorId" FROM "EmployeeSupervisors" s
                        JOIN ancestors a ON a."Value" = s."EmployeeId"
                        JOIN "Employees" e ON e."Id" = s."SupervisorId" AND e."OrganizationId" = s."OrganizationId"
                        WHERE s."OrganizationId" = {organizationId} AND s."DeletedAt" IS NULL AND e."DeletedAt" IS NULL
                    ) SELECT "Value" FROM ancestors WHERE "Value" <> {employeeId}
                    """).ToArrayAsync(ct);
    }

    public async Task<Guid[]> DescendantsAsync(Guid employeeId, CancellationToken ct)
    {
        if (!await db.Employees.AnyAsync(e => e.Id == employeeId, ct))
            return [];

        var organizationId = db.CurrentOrganizationId ?? throw new ApiException(403, "A organization is required.");

        return await db.Database.SqlQuery<Guid>(
                   $"""
                    WITH RECURSIVE descendants AS (
                        SELECT s."EmployeeId" AS "Value" FROM "EmployeeSupervisors" s
                        JOIN "Employees" e ON e."Id" = s."EmployeeId" AND e."OrganizationId" = s."OrganizationId"
                        WHERE s."OrganizationId" = {organizationId} AND s."SupervisorId" = {employeeId}
                          AND s."DeletedAt" IS NULL AND e."DeletedAt" IS NULL
                        UNION
                        SELECT s."EmployeeId" FROM "EmployeeSupervisors" s
                        JOIN descendants d ON d."Value" = s."SupervisorId"
                        JOIN "Employees" e ON e."Id" = s."EmployeeId" AND e."OrganizationId" = s."OrganizationId"
                        WHERE s."OrganizationId" = {organizationId} AND s."DeletedAt" IS NULL AND e."DeletedAt" IS NULL
                    ) SELECT "Value" FROM descendants WHERE "Value" <> {employeeId}
                    """).ToArrayAsync(ct);
    }

    public static AnnouncementAudienceInput Input(Announcement a)
        => new()
        {
            TargetAllEmployees = a.TargetAllEmployees,
            AudienceGroups = a.AudienceGroups.OrderBy(g => g.Position).Select(g => new AnnouncementAudienceGroupInput
            {
                TargetSubordinatesOnly = g.TargetSubordinatesOnly,
                BranchIds = g.BranchTargets.Select(t => t.BranchId).ToArray(),
                DepartmentIds = g.DepartmentTargets.Select(t => t.DepartmentId).ToArray(),
                DesignationIds = g.DesignationTargets.Select(t => t.DesignationId).ToArray()
            }).ToArray()
        };

    public static bool Equivalent(AnnouncementAudienceInput left, AnnouncementAudienceInput right)
    {
        static string GroupKey(AnnouncementAudienceGroupInput g)
            => $"{g.TargetSubordinatesOnly}:{string.Join(',', g.BranchIds.Distinct().Order())}|" +
               $"{string.Join(',', g.DepartmentIds.Distinct().Order())}|{string.Join(',', g.DesignationIds.Distinct().Order())}";

        return left.TargetAllEmployees == right.TargetAllEmployees &&
               left.AudienceGroups.Select(GroupKey).ToHashSet().SetEquals(right.AudienceGroups.Select(GroupKey));
    }

    public IQueryable<Announcement> Managed(ICurrentUserService user)
    {
        var scope = user.GetScope(AppPermissions.AnnouncementsManage);

        if (!scope.HasAny)
            return db.Announcements.Where(a => false);
        if (scope.IsGlobal)
            return db.Announcements;

        var branches = scope.AllowedBranchIds.ToArray();
        var departments = scope.AllowedDepartmentIds.ToArray();
        var organizationId = db.CurrentOrganizationId ?? throw new ApiException(403, "A organization is required.");

        // Historical references remain restrictive after organizational soft deletion.
        var departmentRows = db.Database.SqlQuery<AnnouncementDepartmentScope>(
            $"SELECT \"Id\", \"BranchId\" FROM \"Departments\" WHERE \"OrganizationId\" = {organizationId}");
        var designationRows = db.Database.SqlQuery<AnnouncementDesignationScope>(
            $"""
             SELECT d."Id", d."DepartmentId", p."BranchId" FROM "Designations" d
             JOIN "Departments" p ON p."Id" = d."DepartmentId" AND p."OrganizationId" = d."OrganizationId"
             WHERE d."OrganizationId" = {organizationId}
             """);

        return db.Announcements.Where(a => a.AuthorEmployeeId == user.EmployeeId &&
                                           !a.TargetAllEmployees &&
                                           a.AudienceGroups.Any() &&
                                           !a.AudienceGroups.Any(g =>
                                               !((g.TargetSubordinatesOnly && scope.AllowsDirectReportsOnly) ||
                                                 (!g.DepartmentTargets.Any(t => departmentRows.Any(d
                                                      => d.Id == t.DepartmentId &&
                                                         !departments.Contains(d.Id) &&
                                                         !branches.Contains(d.BranchId))) &&
                                                  !g.DesignationTargets.Any(t => designationRows.Any(d
                                                      => d.Id == t.DesignationId &&
                                                         !departments.Contains(d.DepartmentId) &&
                                                         !branches.Contains(d.BranchId))) &&
                                                  (g.DepartmentTargets.Any() ||
                                                   g.DesignationTargets.Any() ||
                                                   (g.BranchTargets.Any() &&
                                                    !g.BranchTargets.Any(t => !branches.Contains(t.BranchId))))))));
    }

    public async Task ValidateAsync(AnnouncementAudienceInput input, UserPermissionScope scope, CancellationToken ct)
    {
        if (input.AudienceGroups == null || input.AudienceGroups.Length > MaxAudienceGroups)
            throw new ApiException(400, $"Choose at most {MaxAudienceGroups} audience groups.");
        if (input.TargetAllEmployees ? input.AudienceGroups.Length != 0 : input.AudienceGroups.Length == 0)
            throw new ApiException(400, "Choose everyone or at least one audience group.");
        if (!scope.HasAny || (input.TargetAllEmployees && !scope.IsGlobal))
            throw new ApiException(403, "Announcement audience exceeds your authority.");

        foreach (var g in input.AudienceGroups)
        {
            if (g.BranchIds.Contains(Guid.Empty) ||
                g.DepartmentIds.Contains(Guid.Empty) ||
                g.DesignationIds.Contains(Guid.Empty))
                throw new ApiException(400, "Target IDs must be nonempty UUIDs.");
            if (g is
                {
                    TargetSubordinatesOnly: false,
                    BranchIds.Length: 0,
                    DepartmentIds.Length: 0,
                    DesignationIds.Length: 0
                })
                throw new ApiException(400, "Each group needs at least one audience selection.");
        }

        if (input.AudienceGroups.Sum(g => g.BranchIds.Length) > MaxTargetsPerDimension ||
            input.AudienceGroups.Sum(g => g.DepartmentIds.Length) > MaxTargetsPerDimension ||
            input.AudienceGroups.Sum(g => g.DesignationIds.Length) > MaxTargetsPerDimension)
        {
            throw new ApiException(
                400,
                $"Choose at most {MaxTargetsPerDimension} targets per dimension across all groups.");
        }

        foreach (var g in input.AudienceGroups)
        {
            var branches = g.BranchIds.Distinct().ToArray();
            var departments = await db.Departments.Where(d => g.DepartmentIds.Contains(d.Id))
                                      .Select(d => new { d.Id, d.BranchId }).ToArrayAsync(ct);
            var designations = await db.Designations
                                       .Where(d => g.DesignationIds.Contains(d.Id) && d.Department.DeletedAt == null)
                                       .Select(d => new { d.Id, d.DepartmentId, d.Department.BranchId })
                                       .ToArrayAsync(ct);

            if (await db.Branches.CountAsync(b => branches.Contains(b.Id), ct) != branches.Length ||
                departments.Length != g.DepartmentIds.Distinct().Count() ||
                designations.Length != g.DesignationIds.Distinct().Count())
                throw new ApiException(404, "An audience target was not found.");

            if (scope.IsGlobal || (g.TargetSubordinatesOnly && scope.AllowsDirectReportsOnly))
                continue;

            var covered = departments.All(d
                              => scope.AllowedDepartmentIds.Contains(d.Id) ||
                                 scope.AllowedBranchIds.Contains(d.BranchId)) &&
                          designations.All(d
                              => scope.AllowedDepartmentIds.Contains(d.DepartmentId) ||
                                 scope.AllowedBranchIds.Contains(d.BranchId)) &&
                          (departments.Length > 0 ||
                           designations.Length > 0 ||
                           (branches.Length > 0 && branches.All(scope.AllowedBranchIds.Contains)));

            if (!covered)
                throw new ApiException(403, "Announcement audience exceeds your authority.");
        }
    }

    public async Task<IQueryable<Announcement>> FeedAsync(Guid employeeId, DateTime now, CancellationToken ct)
    {
        var assignment = await db.Employees.Where(e => e.Id == employeeId)
                                 .Select(e => new { e.BranchId, e.DepartmentId, e.DesignationId })
                                 .SingleOrDefaultAsync(ct);

        if (assignment == null)
            return db.Announcements.Where(a => false);

        var ancestors = await AncestorsAsync(employeeId, ct);

        return db.Announcements.Where(a => a.Status == AnnouncementStatus.Published &&
                                           a.PublishedAt <= now &&
                                           (a.ExpiresAt == null || a.ExpiresAt > now) &&
                                           (a.TargetAllEmployees ||
                                            a.AudienceGroups.Any(g =>
                                                (!g.TargetSubordinatesOnly || ancestors.Contains(a.AuthorEmployeeId)) &&
                                                (!g.BranchTargets.Any() ||
                                                 g.BranchTargets.Any(t => t.BranchId == assignment.BranchId)) &&
                                                (!g.DepartmentTargets.Any() ||
                                                 g.DepartmentTargets.Any(t
                                                     => t.DepartmentId == assignment.DepartmentId)) &&
                                                (!g.DesignationTargets.Any() ||
                                                 g.DesignationTargets.Any(t
                                                     => t.DesignationId == assignment.DesignationId)))));
    }

    public async Task<IQueryable<Employee>> RecipientsAsync(AnnouncementAudienceInput input,
                                                            Guid authorId,
                                                            CancellationToken ct)
    {
        var employees = db.Employees.IgnoreAutoIncludes();

        if (input.TargetAllEmployees)
            return employees;

        var descendants = input.AudienceGroups.Any(g => g.TargetSubordinatesOnly)
                              ? await DescendantsAsync(authorId, ct)
                              : [];
        Expression<Func<Employee, bool>> predicate = e => false;

        foreach (var g in input.AudienceGroups)
        {
            var branches = g.BranchIds;
            var departments = g.DepartmentIds;
            var designations = g.DesignationIds;
            Expression<Func<Employee, bool>> match = e =>
                (!g.TargetSubordinatesOnly || descendants.Contains(e.Id)) &&
                (branches.Length == 0 || (e.BranchId.HasValue && branches.Contains(e.BranchId.Value))) &&
                (departments.Length == 0 || (e.DepartmentId.HasValue && departments.Contains(e.DepartmentId.Value))) &&
                (designations.Length == 0 ||
                 (e.DesignationId.HasValue && designations.Contains(e.DesignationId.Value)));
            var body =
                new ParameterReplacerExpressionVisitor(match.Parameters[0], predicate.Parameters[0]).Visit(match.Body);
            predicate = Expression.Lambda<Func<Employee, bool>>(
                Expression.OrElse(predicate.Body, body),
                predicate.Parameters);
        }

        return employees.Where(predicate);
    }
}

internal sealed record AnnouncementDepartmentScope(Guid Id, Guid BranchId);

internal sealed record AnnouncementDesignationScope(Guid Id, Guid DepartmentId, Guid BranchId);