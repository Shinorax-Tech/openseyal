using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Policies;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Policies;

public class GetAttendancePolicyTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetAttendancePolicy_ValidId_ReturnsExpectedPolicy()
    {
        var branch = new Branch
            { OrganizationId = DefaultOrganizationId, Name = "Policy Branch", Code = $"PB-{Guid.NewGuid():N}"[..10] };
        var policy = new AttendancePolicy
        {
            OrganizationId = DefaultOrganizationId,
            BranchId = branch.Id,
            FullDayHours = 7.5m,
            HalfDayHours = 3.5m,
            OvertimeHours = 2m,
            AllowedPunchMethods = PunchMethod.Biometric | PunchMethod.Location,
            RequireLocationVerification = true,
            AllowEmployeeRegularization = true
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(branch);
            db.AttendancePolicies.Add(policy);
            await db.SaveChangesAsync();
        });

        var req = new GetAttendancePolicyRequest { Id = policy.Id };
        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetAttendancePolicyEndpoint, GetAttendancePolicyRequest, AttendancePolicyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(policy.Id);
        res.BranchId.ShouldBe(branch.Id);
        res.BranchName.ShouldBe("Policy Branch");
        res.IsDefault.ShouldBeFalse();
        res.FullDayHours.ShouldBe(7.5m);
        res.HalfDayHours.ShouldBe(3.5m);
        res.OvertimeHours.ShouldBe(2m);
        res.AllowedPunchMethods.ShouldBe(PunchMethod.Biometric | PunchMethod.Location);
        res.RequireLocationVerification.ShouldBeTrue();
        res.AllowEmployeeRegularization.ShouldBeTrue();
    }

    [Fact]
    public async Task GetAttendancePolicy_NonExistentId_ReturnsNotFound()
    {
        var req = new GetAttendancePolicyRequest { Id = Guid.NewGuid() };
        var client = CreateClient();

        var (rsp, _) =
            await client.GETAsync<GetAttendancePolicyEndpoint, GetAttendancePolicyRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task DeletedPolicy_ReadTokenThroughApi_EnablesRestore()
    {
        var policy = new AttendancePolicy { OrganizationId = DefaultOrganizationId };
        await ExecuteDbContextAsync(async db =>
        {
            db.AttendancePolicies.Add(policy);
            await db.SaveChangesAsync();
        });
        var originalToken = policy.xmin.ToString();
        var deleted = await CreateIdempotentClient()
                          .DELETEAsync<DeleteAttendancePolicyEndpoint, DeleteAttendancePolicyRequest>(
                              new() { Id = policy.Id, IfMatch = $"\"{originalToken}\"" });
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var client = CreateClient();
        var (hidden, _) =
            await client.GETAsync<GetAttendancePolicyEndpoint, GetAttendancePolicyRequest, AttendancePolicyResponse>(
                new() { Id = policy.Id });
        hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var (_, activePage) =
            await client
                .GETAsync<GetAttendancePoliciesEndpoint, GetAttendancePoliciesRequest,
                    Paging<AttendancePolicyResponse>>(new());
        activePage.Count.ShouldBe(0);

        var (read, body) =
            await client.GETAsync<GetAttendancePolicyEndpoint, GetAttendancePolicyRequest, AttendancePolicyResponse>(
                new() { Id = policy.Id, IncludeDeleted = true });
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.DeletedAt.ShouldNotBeNull();
        body.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        body.ConcurrencyToken.ShouldNotBe(originalToken);
        var (listed, page) =
            await client
                .GETAsync<GetAttendancePoliciesEndpoint, GetAttendancePoliciesRequest,
                    Paging<AttendancePolicyResponse>>(new() { IncludeDeleted = true, Filter = "DeletedAt!=null" });
        listed.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Count.ShouldBe(1);
        var row = page.Data.Single();
        row.Id.ShouldBe(policy.Id);
        row.DeletedAt.ShouldBe(body.DeletedAt);
        row.ConcurrencyToken.ShouldBe(body.ConcurrencyToken);

        var (stale, _) = await CreateIdempotentClient()
                             .POSTAsync<RestoreAttendancePolicyEndpoint, RestoreAttendancePolicyRequest,
                                 AttendancePolicyResponse>(new() { Id = policy.Id, IfMatch = $"\"{originalToken}\"" });
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        var (restored, result) = await CreateIdempotentClient()
                                     .POSTAsync<RestoreAttendancePolicyEndpoint, RestoreAttendancePolicyRequest,
                                         AttendancePolicyResponse>(
                                         new() { Id = policy.Id, IfMatch = $"\"{row.ConcurrencyToken}\"" });
        restored.StatusCode.ShouldBe(HttpStatusCode.OK);
        result.DeletedAt.ShouldBeNull();
        result.ConcurrencyToken.ShouldNotBe(row.ConcurrencyToken);
    }

    [Fact]
    public async Task IncludeDeleted_PreservesBranchScope()
    {
        var policy = new AttendancePolicy { OrganizationId = DefaultOrganizationId };
        policy.BranchId = DefaultBranchId;
        await ExecuteDbContextAsync(async db =>
        {
            db.AttendancePolicies.Add(policy);
            await db.SaveChangesAsync();
            db.AttendancePolicies.Remove(policy);
            await db.SaveChangesAsync();
        });
        var permission = AppPermissions.AttendanceRead;
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", permission);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                    {
                        new PermissionScopeClaim(permission, false, [Guid.NewGuid()])
                    }));
        });
        var (read, _) =
            await client.GETAsync<GetAttendancePolicyEndpoint, GetAttendancePolicyRequest, AttendancePolicyResponse>(
                new() { Id = policy.Id, IncludeDeleted = true });
        read.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        var (listed, page) =
            await client
                .GETAsync<GetAttendancePoliciesEndpoint, GetAttendancePoliciesRequest,
                    Paging<AttendancePolicyResponse>>(new() { IncludeDeleted = true });
        listed.StatusCode.ShouldBe(HttpStatusCode.OK);
        page.Count.ShouldBe(0);
        page.Data.ShouldBeEmpty();
    }
}