using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.CoreHR.Designations;

public class GetDesignationHierarchyRequest
{
    [QueryParam]
    public Guid? DepartmentId { get; set; }

    [QueryParam]
    public Guid? BranchId { get; set; }
}

internal sealed class DesignationFlatDto
{
    public Guid Id { get; set; }
    public Guid DepartmentId { get; set; }
    public string DepartmentName { get; set; } = string.Empty;
    public Guid BranchId { get; set; }
    public string BranchName { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public Guid? ParentDesignationId { get; set; }
    public int Level { get; set; }
    public string? ProfileImageKey { get; set; }
    public string? ProfileImageConcurrencyToken { get; set; }
    public string xmin { get; set; } = string.Empty;
}

public class GetDesignationHierarchyEndpoint(AppDbContext dbContext,
                                             ICurrentUserService currentUser,
                                             IStorageService storageService)
    : Endpoint<GetDesignationHierarchyRequest, List<DesignationResponse>>
{
    public override void Configure()
    {
        Get("designations/hierarchy");
        Group<CoreHRGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
        Definition.AnyPermission(AppPermissions.DesignationsManage, AppPermissions.EmployeesRead);
    }

    public override async Task HandleAsync(GetDesignationHierarchyRequest req, CancellationToken ct)
    {
        var flatHierarchy = await dbContext.Database.SqlQuery<DesignationFlatDto>(
                                $"""
                                 WITH RECURSIVE DesignationTree AS (
                                     -- Base case: Root designations
                                     SELECT d."Id", d."Title", d."DepartmentId", d."ParentDesignationId", 0 AS "Level", d."xmin"::text AS "xmin"
                                     FROM "Designations" d
                                     INNER JOIN "Departments" dept ON dept."Id" = d."DepartmentId"
                                     WHERE d."OrganizationId" = {currentUser.OrganizationId}
                                       AND ({req.DepartmentId}::uuid IS NULL OR d."DepartmentId" = {req.DepartmentId})
                                       AND ({req.BranchId}::uuid IS NULL OR dept."BranchId" = {req.BranchId})
                                       AND d."ParentDesignationId" IS NULL
                                       AND d."DeletedAt" IS NULL

                                     UNION ALL

                                     -- Recursive step: Child designations
                                     SELECT d."Id", d."Title", d."DepartmentId", d."ParentDesignationId", dt."Level" + 1, d."xmin"::text AS "xmin"
                                     FROM "Designations" d
                                     INNER JOIN DesignationTree dt ON d."ParentDesignationId" = dt."Id"
                                     WHERE d."DeletedAt" IS NULL
                                 )
                                 SELECT 
                                     dt."Id", 
                                     dt."Title", 
                                     dt."DepartmentId",
                                     dept."Name" AS "DepartmentName",
                                     dept."BranchId" AS "BranchId",
                                     b."Name" AS "BranchName",
                                     dt."ParentDesignationId", 
                                     dt."Level",
                                     dt."xmin",
                                     pi."ObjectKey" AS "ProfileImageKey",
                                     pi."xmin"::text AS "ProfileImageConcurrencyToken"
                                 FROM DesignationTree dt
                                 INNER JOIN "Departments" dept ON dept."Id" = dt."DepartmentId"
                                 INNER JOIN "Branches" b ON b."Id" = dept."BranchId"
                                 LEFT JOIN "ProfileImages" pi 
                                     ON pi."DesignationId" = dt."Id" AND pi."Type" = 'Designation'
                                 ORDER BY dt."Level", dt."Title"
                                 """).ToListAsync(ct);

        var dict = flatHierarchy.ToDictionary(
            d => d.Id,
            d => new DesignationResponse
            {
                DeletedAt = null,
                Id = d.Id,
                DepartmentId = d.DepartmentId,
                DepartmentName = d.DepartmentName,
                BranchId = d.BranchId,
                BranchName = d.BranchName,
                Title = d.Title,
                ParentDesignationId = d.ParentDesignationId,
                Level = d.Level,
                ProfileImageUrl = storageService.GetPublicUrl(d.ProfileImageKey),
                ProfileImageConcurrencyToken = d.ProfileImageConcurrencyToken,
                ConcurrencyToken = d.xmin
            });

        foreach (var item in dict.Values)
        {
            if (item.ParentDesignationId.HasValue && dict.TryGetValue(item.ParentDesignationId.Value, out var parent))
                item.ParentDesignationTitle = parent.Title;
        }

        var rootNodes = new List<DesignationResponse>();

        foreach (var item in dict.Values)
        {
            if (item.ParentDesignationId.HasValue && dict.TryGetValue(item.ParentDesignationId.Value, out var parent))
                parent.SubDesignations.Add(item);
            else
                rootNodes.Add(item);
        }

        await Send.OkAsync(rootNodes, ct);
    }
}