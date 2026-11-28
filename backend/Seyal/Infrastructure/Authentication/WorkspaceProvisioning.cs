using Clerk.BackendAPI;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Common;
using Seyal.Features.Identity.Profile;

namespace Seyal.Infrastructure.Authentication;

internal static class WorkspaceProvisioning
{
    public static async Task<Guid> RunAsync(IServiceProvider services,
                                            IConfiguration configuration,
                                            CancellationToken ct)
    {
        var name = configuration["Provisioning:Name"]?.Trim();
        var timezone = configuration["Provisioning:Timezone"]?.Trim() ?? "UTC";
        var clerkId = configuration["Provisioning:OwnerClerkId"]?.Trim();

        if (name == null ||
            name.Length is < 2 or > 100 ||
            timezone.Length > 100 ||
            !TimezoneValidator.IsValid(timezone) ||
            string.IsNullOrWhiteSpace(clerkId) ||
            clerkId.Length > 256 ||
            !Enum.TryParse<BusinessEntityType>(configuration["Provisioning:Type"], true, out var type) ||
            !Enum.IsDefined(type))
            throw new InvalidOperationException(
                "Set Provisioning:Name, a valid Provisioning:Timezone, Provisioning:Type, and Provisioning:OwnerClerkId.");

        var dbContext = services.GetRequiredService<AppDbContext>();
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
        await dbContext.Database.ExecuteSqlRawAsync(
            "SELECT pg_advisory_xact_lock(hashtextextended('single-organization', 0))",
            ct);
        var existing = await dbContext.Organizations.IgnoreQueryFilters()
                                      .Select(o => new
                                      {
                                          o.Id, o.Name, o.Timezone, o.Type, o.DeletedAt,
                                          o.Owner.ClerkId, OwnerDeletedAt = o.Owner.DeletedAt
                                      })
                                      .SingleOrDefaultAsync(ct);

        if (existing != null)
        {
            if (existing.DeletedAt == null &&
                existing.OwnerDeletedAt == null &&
                existing.Name == name &&
                existing.Timezone == timezone &&
                existing.Type == type &&
                existing.ClerkId == clerkId)
                return existing.Id;

            throw new InvalidOperationException(
                "This database already has an organization with different settings or an inactive owner.");
        }

        var clerk = services.GetRequiredService<IClerkBackendApi>();
        var identity = (await clerk.Users.GetAsync(clerkId)).User;

        if (identity == null ||
            identity.Id != clerkId ||
            identity.Banned ||
            identity.Locked ||
            identity.Deprovisioned == true)
            throw new InvalidOperationException("The configured Clerk owner must be an active identity.");

        var primaryEmail = identity.EmailAddresses.FirstOrDefault(e => e.Id == identity.PrimaryEmailAddressId);
        var email = primaryEmail?.EmailAddressValue?.Trim();

        if (string.IsNullOrWhiteSpace(email) ||
            !string.Equals(
                IdentityBootstrapEndpoint.VerificationStatus(primaryEmail?.Verification),
                "verified",
                StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The configured Clerk owner must have a verified primary email.");

        var owner = new User
        {
            ClerkId = clerkId, Email = email,
            FirstName = identity.FirstName ?? string.Empty, LastName = identity.LastName ?? string.Empty
        };
        var organization = new Organization { Name = name, Timezone = timezone, Type = type, OwnerId = owner.Id };

        var clock = services.GetRequiredService<TimeProvider>();
        var now = clock.GetUtcNow();
        await InsertOrganizationAndOwnerAsync(dbContext, organization, owner, now.UtcDateTime, ct);

        dbContext.CurrentOrganizationId = organization.Id;
        dbContext.Employees.Add(
            new()
            {
                UserId = owner.Id, OrganizationId = organization.Id, Status = EmployeeStatus.Active,
                JoinedAt = DateOnly.FromDateTime(
                    TimeZoneInfo.ConvertTime(now, TimeZoneInfo.FindSystemTimeZoneById(timezone)).DateTime)
            });

        var defaultRoles = RoleSeederService.GetDefaultRolesForOrganization(organization.Id);
        dbContext.Roles.AddRange(defaultRoles);

        // Assign the Admin role to the owner
        var adminRole = defaultRoles.First(r => r.Name == AppRoles.Admin);
        var userRole = new UserRole { UserId = owner.Id, RoleId = adminRole.Id, OrganizationId = organization.Id };
        dbContext.UserRoles.Add(userRole);

        // Generate and Seed Default Organization Policies
        var defaultPolicies = OrganizationPolicySeederService.GetDefaultPoliciesForOrganization(organization.Id);
        dbContext.LeavePolicies.AddRange(defaultPolicies.LeavePolicies);
        dbContext.WfhPolicies.Add(defaultPolicies.WfhPolicy);
        dbContext.AttendancePolicies.Add(defaultPolicies.AttendancePolicy);
        dbContext.OvertimePolicies.Add(defaultPolicies.OvertimePolicy);
        dbContext.ResignationPolicies.Add(defaultPolicies.ResignationPolicy);
        dbContext.ApprovalConfigurations.AddRange(defaultPolicies.ApprovalConfigurations);
        dbContext.WorkWeekProfiles.Add(defaultPolicies.WorkWeekProfile);
        dbContext.Shifts.Add(defaultPolicies.Shift);
        dbContext.OnboardingTemplates.AddRange(defaultPolicies.OnboardingTemplates);

        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        await services.GetRequiredService<IUserContextService>().InvalidateUserContextAsync(clerkId, ct);

        return organization.Id;
    }

    internal static Task InsertOrganizationAndOwnerAsync(AppDbContext dbContext,
                                                         Organization organization,
                                                         User owner,
                                                         DateTime utcNow,
                                                         CancellationToken ct)

        // Both foreign keys are checked at the end of this statement.
        => dbContext.Database.ExecuteSqlAsync(
            $"""
             WITH initial_owner AS (
                 INSERT INTO "Users" (
                     "Id", "OrganizationId", "ClerkId", "Email", "FirstName", "LastName", "CreatedAt", "UpdatedAt")
                 VALUES (
                     {owner.Id}, {organization.Id}, {owner.ClerkId}, {owner.Email},
                     {owner.FirstName}, {owner.LastName}, {utcNow}, {utcNow})
                 RETURNING "Id"
             )
             INSERT INTO "Organizations" (
                 "Id", "OwnerId", "Name", "Timezone", "Type", "Status", "CreatedAt", "UpdatedAt")
             SELECT {organization.Id}, "Id", {organization.Name}, {organization.Timezone},
                    {organization.Type.ToString()}, {organization.Status.ToString()}, {utcNow}, {utcNow}
             FROM initial_owner
             """,
            ct);
}