using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.CoreHR.Invitations;

public sealed class GetOnboardingEmployeeCodePreviewRequest
{
    [QueryParam]
    public Guid BranchId { get; set; }

    [QueryParam]
    public Guid? DepartmentId { get; set; }

    [QueryParam]
    public DateOnly? JoinedAt { get; set; }
}

public sealed class GetOnboardingEmployeeCodePreviewEndpoint(AppDbContext db,
                                                             ICurrentUserService user,
                                                             TimeProvider clock)
    : Endpoint<GetOnboardingEmployeeCodePreviewRequest, EmployeeCodePreview>
{
    public override void Configure()
    {
        Get("onboarding/options/employee-code-preview");
        Group<CoreHRGroup>();
        Definition.AnyPermission(AppPermissions.EmployeesManage, AppPermissions.OrganizationManage);
    }

    public override async Task HandleAsync(GetOnboardingEmployeeCodePreviewRequest req, CancellationToken ct)
    {
        if (req.JoinedAt == default(DateOnly))
            throw new ApiException(400, "A valid joining date is required.");

        await OnboardingOptionsQuery.ValidateContextAsync(db, user, req.BranchId, req.DepartmentId, ct);
        var branch = await db.Branches.AsNoTracking().Include(b => b.Organization)
                             .SingleAsync(b => b.Id == req.BranchId, ct);
        var joinedAt = req.JoinedAt ??
                       DateOnly.FromDateTime(
                           TimeZoneInfo.ConvertTime(
                               clock.GetUtcNow(),
                               TimeZoneInfo.FindSystemTimeZoneById(branch.Organization.Timezone)).DateTime);
        var sequence = await db.BranchEmployeeCodeSequences.AsNoTracking().Where(s => s.BranchId == req.BranchId)
                               .Select(s => (int?)s.LastSequenceNumber).SingleOrDefaultAsync(ct) ??
                       0;
        var pattern = string.IsNullOrWhiteSpace(branch.EmployeeCodePattern)
                          ? "{BRANCH_CODE}-{SEQ:4}"
                          : branch.EmployeeCodePattern;
        string example;
        do
            example = EmployeeCodeGeneratorService.RenderPattern(pattern, branch, joinedAt, ++sequence);
        while (await db.Employees.AnyAsync(
                   e => e.EmployeeCode != null && e.EmployeeCode.ToUpper() == example.ToUpper(),
                   ct) ||
               await db.Invitations.AnyAsync(
                   i => i.Status == InvitationStatus.Pending &&
                        i.CustomEmployeeCode != null &&
                        i.CustomEmployeeCode.ToUpper() == example.ToUpper(),
                   ct));
        await Send.OkAsync(new(pattern, example), ct);
    }
}