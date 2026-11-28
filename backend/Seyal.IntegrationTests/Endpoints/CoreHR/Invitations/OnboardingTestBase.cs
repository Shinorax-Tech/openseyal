using Clerk.BackendAPI.Models.Operations;
using Clerk.BackendAPI.Utils.Retries;
using Moq;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Invitations;
using Seyal.IntegrationTests.Setup;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Invitations;

public abstract class OnboardingTestBase(SeyalAppFixture app) : SeyalTestBase(app)
{
    protected async Task<CreateOnboardingInvitationRequest> RequestAsync()
        => await ExecuteDbContextAsync(async db =>
        {
            var snapshot = new Invitation { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId };
            await OnboardingTestData.CompleteAsync(db, snapshot);
            var role = new Role
                { OrganizationId = DefaultOrganizationId, Name = "Onboarding role", IsScopedAssignable = true };
            db.Roles.Add(role);
            await db.SaveChangesAsync();

            return new CreateOnboardingInvitationRequest
            {
                Email = $"invited_{TestExecutionId}@test.com", FirstName = " Jane ", LastName = " Doe ",
                JoinedAt = new(2026, 11, 15),
                InitialAssignment = new(
                    snapshot.BranchId.Value,
                    snapshot.DepartmentId!.Value,
                    snapshot.DesignationId!.Value,
                    snapshot.ShiftId!.Value,
                    snapshot.WorkWeekProfileId!.Value),
                RoleAssignments = [new(role.Id, DefaultBranchId)],
                Supervisors = [new(DefaultEmployeeId, SupervisorType.Primary)]
            };
        });

    protected async Task<(Guid[] Local, Guid Global, Guid Other)> SeedScheduleOptionsAsync(bool shifts)
    {
        return await ExecuteDbContextAsync(async db =>
        {
            var other = new Branch { OrganizationId = DefaultOrganizationId, Name = "Other", Code = "OTHER" };
            db.Branches.Add(other);
            var ids = new List<Guid>();

            foreach (var (name, branch, deleted) in new (string, Guid?, bool)[]
                     {
                         ("Picker Z local 1", DefaultBranchId, false),
                         ("Picker Z local 2", DefaultBranchId, false),
                         ("Picker A global", null, false),
                         ("Picker B other", other.Id, false),
                         ("Picker deleted", null, true)
                     })
            {
                var deletedAt = deleted ? (DateTime?)new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc) : null;

                if (shifts)
                {
                    var entity = new Shift
                    {
                        OrganizationId = DefaultOrganizationId, Name = name, BranchId = branch, DeletedAt = deletedAt
                    };
                    db.Shifts.Add(entity);
                    ids.Add(entity.Id);
                }
                else
                {
                    var entity = new WorkWeekProfile
                    {
                        OrganizationId = DefaultOrganizationId, Name = name, BranchId = branch, DeletedAt = deletedAt
                    };
                    db.WorkWeekProfiles.Add(entity);
                    ids.Add(entity.Id);
                }
            }
            await db.SaveChangesAsync();

            return (ids.Take(2).ToArray(), ids[2], ids[3]);
        });
    }

    protected void MockInvitation()
        => ClerkMock.Setup(c => c.Invitations.CreateAsync(
                        It.IsAny<CreateInvitationRequestBody>(),
                        It.IsAny<RetryConfig>()))
                    .ReturnsAsync(
                        new CreateInvitationResponse { Invitation = new() { Id = $"clerk_{TestExecutionId}" } });

    protected void VerifyNoInvitation()
        => ClerkMock.Verify(
            c => c.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()),
            Times.Never);
}