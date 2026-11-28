using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Moq;
using Npgsql;
using Seyal.Data;
using Seyal.Domain.Common;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services;

public class CurrentUserScopeTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public void OrganizationDefault_RequiresGlobalPermissionForItsOwnSetting()
    {
        var actor = Actor(AppPermissions.AttendanceManage, new(false, new HashSet<Guid> { DefaultBranchId }));
        actor.CanAccess(AppPermissions.AttendanceManage, null).ShouldBeFalse();
        Should.Throw<ApiException>(() => actor.EnsureScope(AppPermissions.AttendanceManage, null))
              .StatusCode.ShouldBe(403);
        actor.EnsureScope(AppPermissions.AttendanceManage, DefaultBranchId);
        Should.Throw<ApiException>(() => actor.EnsureScope(AppPermissions.LeavesManage, DefaultBranchId));
    }

    [Fact]
    public void DepartmentGrant_DoesNotConferBranchWideAccess()
    {
        var department = Guid.NewGuid();
        var actor = Actor(
            AppPermissions.DepartmentsManage,
            new(false, new HashSet<Guid>(), new HashSet<Guid> { department }));
        actor.EnsureScope(AppPermissions.DepartmentsManage, DefaultBranchId, department);
        actor.CanAccess(AppPermissions.DepartmentsManage, DefaultBranchId).ShouldBeFalse();
        actor.CanAccess(AppPermissions.DepartmentsManage, DefaultBranchId, Guid.NewGuid()).ShouldBeFalse();
    }

    [Fact]
    public void SelfAccess_MustBeExplicit()
    {
        var actor = Actor(AppPermissions.AttendanceManage, UserPermissionScope.None);
        actor.CanAccess(AppPermissions.AttendanceManage, DefaultBranchId).ShouldBeFalse();
        actor.EnsureScope(AppPermissions.AttendanceManage, DefaultBranchId, isSelf: true);
    }

    [Fact]
    public async Task Save_RejectsPolicyWithUnknownOrganization()
    {
        await ExecuteDbContextAsync(async source =>
        {
            await using var db = CreateContext(
                source,
                Actor(AppPermissions.AttendanceManage, new(true, new HashSet<Guid>())));
            var ct = TestContext.Current.CancellationToken;
            var policy = new AttendancePolicy { OrganizationId = DefaultOrganizationId };
            db.AttendancePolicies.Add(policy);
            await db.SaveChangesAsync(ct);

            policy.OrganizationId = Guid.NewGuid();
            var error = await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync(ct));
            var postgres = error.InnerException.ShouldBeOfType<PostgresException>();
            postgres.SqlState.ShouldBe(PostgresErrorCodes.ForeignKeyViolation);
            postgres.ConstraintName.ShouldBe("FK_AttendancePolicies_Organizations_OrganizationId");
        });
    }

    [Fact]
    public async Task Save_DoesNotInterpretActorPermissions()
    {
        await ExecuteDbContextAsync(async source =>
        {
            await using var db =
                CreateContext(source, Actor(AppPermissions.AttendanceManage, UserPermissionScope.None));
            var policy = new AttendancePolicy { OrganizationId = DefaultOrganizationId };
            db.AttendancePolicies.Add(policy);
            await db.SaveChangesAsync();
            policy.Id.ShouldNotBe(Guid.Empty);
        });
    }

    private ICurrentUserService Actor(string permission, UserPermissionScope scope)
    {
        var actor = new Mock<ICurrentUserService> { CallBase = true };
        actor.SetupGet(a => a.IsAuthenticated).Returns(true);
        actor.SetupGet(a => a.OrganizationId).Returns(DefaultOrganizationId);
        actor.SetupGet(a => a.EmployeeId).Returns(DefaultEmployeeId);
        actor.Setup(a => a.GetScope(It.IsAny<string>())).Returns(UserPermissionScope.None);
        actor.Setup(a => a.GetScope(permission)).Returns(scope);

        return actor.Object;
    }

    private static AppDbContext CreateContext(AppDbContext source, ICurrentUserService actor)
        => new((DbContextOptions<AppDbContext>)source.GetService<IDbContextOptions>(), actor);
}