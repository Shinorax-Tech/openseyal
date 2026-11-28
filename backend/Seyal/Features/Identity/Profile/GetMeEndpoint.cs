using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.BankDetails;
using Seyal.Features.CoreHR.Contacts;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Identity.Profile;

public class MeResponse
{
    public Guid UserId { get; set; }
    public Guid? EmployeeId { get; set; }
    public string? EmployeeCode { get; set; }
    public string ConcurrencyToken { get; set; } = string.Empty;
    public Guid? OrganizationId { get; set; }
    public string? OrganizationName { get; set; }
    public string FirstName { get; set; } = string.Empty;
    public string LastName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = [];
    public List<string> Permissions { get; set; } = [];
    public Dictionary<string, UserPermissionScopeDto> Scopes { get; set; } = new();
    public string? ProfileImageUrl { get; set; }

    public Guid? DepartmentId { get; set; }
    public string? DepartmentName { get; set; }
    public Guid? DesignationId { get; set; }
    public string? DesignationTitle { get; set; }
    public Guid? BranchId { get; set; }
    public string? BranchName { get; set; }
    public List<SupervisorSummary> Supervisors { get; set; } = [];
    public Guid? WorkWeekProfileId { get; set; }
    public string? WorkWeekProfileName { get; set; }
    public DateOnly? JoinedAt { get; set; }
    public string? Status { get; set; }

    // Scheduling
    public Guid? ShiftId { get; set; }
    public string? ShiftName { get; set; }

    // Demographics (Used for Tax Calculations)
    public int NumberOfChildren { get; set; }
    public bool IsSpeciallyAbled { get; set; }
    public DateOnly? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? MaritalStatus { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }

    public BankDetailDto? BankDetail { get; set; }
    public ContactDto? Contact { get; set; }
}

public class UserPermissionScopeDto
{
    public bool IsGlobal { get; set; }
    public Guid[] BranchIds { get; set; } = [];
    public Guid[] DepartmentIds { get; set; } = [];
    public bool DirectReportsOnly { get; set; }
}

public class GetMeEndpoint(AppDbContext dbContext,
                           ICurrentUserService currentUser,
                           IPermissionCacheService permCache,
                           IStorageService storageService)
    : EndpointWithoutRequest<MeResponse>
{
    public override void Configure()
    {
        Get("me");
        Group<IdentityGroup>();
    }

    public override async Task HandleAsync(CancellationToken ct)
    {
        if (currentUser.UserId == null)
        {
            await Send.UnauthorizedAsync(ct);

            return;
        }

        var user = await dbContext.Users
                                  .AsNoTracking()
                                  .Include(u => u.Roles).ThenInclude(ur => ur.Role)
                                  .Include(u => u.Contact)
                                  .Include(u => u.ProfileImage)
                                  .Include(u => u.Organization)
                                  .Include(u => u.Employee).ThenInclude(e => e!.BankDetails)
                                  .Include(u => u.Employee).ThenInclude(e => e!.Shift)
                                  .Include(u => u.Employee).ThenInclude(e => e!.Department)
                                  .Include(u => u.Employee).ThenInclude(e => e!.Designation)
                                  .Include(u => u.Employee).ThenInclude(e => e!.Branch)
                                  .Include(u => u.Employee).ThenInclude(e => e!.Supervisors)
                                  .ThenInclude(s => s.Supervisor).ThenInclude(s => s.User)
                                  .Include(u => u.Employee).ThenInclude(e => e!.WorkWeekProfile)
                                  .FirstOrDefaultAsync(u => u.Id == currentUser.UserId, ct);

        if (user == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var scopes = currentUser.OrganizationId.HasValue
                         ? await permCache.GetUserScopesAsync(
                               currentUser.OrganizationId.Value,
                               currentUser.UserId.Value,
                               ct)
                         : new Dictionary<string, UserPermissionScope>();

        var activeBank = user.Employee?.BankDetails.FirstOrDefault(b => b.EffectiveTo == null);

        var response = new MeResponse
        {
            UserId = user.Id,
            EmployeeId = currentUser.EmployeeId,
            EmployeeCode = user.Employee?.EmployeeCode,
            ConcurrencyToken = user.Employee?.xmin.ToString() ?? user.xmin.ToString(),
            OrganizationId = currentUser.OrganizationId,
            OrganizationName = user.Organization?.Name,
            FirstName = user.FirstName,
            LastName = user.LastName,
            Email = user.Email,
            ProfileImageUrl = storageService.GetPublicUrl(user.ProfileImage?.ObjectKey),
            Roles = user.Roles.Select(ur => ur.Role.Name).ToList(),
            Permissions = scopes.Keys.ToList(),
            Scopes = scopes.ToDictionary(
                entry => entry.Key,
                entry => new UserPermissionScopeDto
                {
                    IsGlobal = entry.Value.IsGlobal,
                    BranchIds = entry.Value.AllowedBranchIds.ToArray(),
                    DepartmentIds = entry.Value.AllowedDepartmentIds.ToArray(),
                    DirectReportsOnly = entry.Value.AllowsDirectReportsOnly
                }),

            DepartmentId = user.Employee?.DepartmentId,
            DepartmentName = user.Employee?.Department?.Name,
            DesignationId = user.Employee?.DesignationId,
            DesignationTitle = user.Employee?.Designation?.Title,
            BranchId = user.Employee?.BranchId,
            BranchName = user.Employee?.Branch?.Name,
            Supervisors = user.Employee?.Supervisors.Select(s => new SupervisorSummary(
                              s.SupervisorId,
                              s.Supervisor.User.FirstName + " " + s.Supervisor.User.LastName,
                              s.Type)).ToList() ??
                          [],
            WorkWeekProfileId = user.Employee?.WorkWeekProfileId,
            WorkWeekProfileName = user.Employee?.WorkWeekProfile?.Name,
            JoinedAt = user.Employee?.JoinedAt,
            Status = user.Employee?.Status.ToString(),

            ShiftId = user.Employee?.ShiftId,
            ShiftName = user.Employee?.Shift?.Name,
            NumberOfChildren = user.Employee?.NumberOfChildren ?? 0,
            IsSpeciallyAbled = user.Employee?.IsSpeciallyAbled ?? false,
            DateOfBirth = user.Employee?.DateOfBirth,
            Gender = user.Employee?.Gender, MaritalStatus = user.Employee?.MaritalStatus,
            EmergencyContactName = user.Employee?.EmergencyContactName,
            EmergencyContactPhone = user.Employee?.EmergencyContactPhone,

            Contact = user.Contact != null
                          ? new ContactDto
                          {
                              DeletedAt = user.Contact.DeletedAt,
                              Phone = user.Contact.Phone,
                              AlternatePhone = user.Contact.AlternatePhone,
                              Email = user.Contact.Email,
                              ConcurrencyToken = user.Contact.xmin.ToString()
                          }
                          : null,
            BankDetail = activeBank != null
                             ? new BankDetailDto
                             {
                                 DeletedAt = activeBank.DeletedAt,
                                 BankName = activeBank.BankName,
                                 AccountNumber = activeBank.AccountNumber,
                                 BankRoutingCode = activeBank.BankRoutingCode,
                                 NationalTaxId = activeBank.NationalTaxId,
                                 ConcurrencyToken = activeBank.xmin.ToString()
                             }
                             : null
        };

        await Send.OkAsync(response, ct);
    }
}