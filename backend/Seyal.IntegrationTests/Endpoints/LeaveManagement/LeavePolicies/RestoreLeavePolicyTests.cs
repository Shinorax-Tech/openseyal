using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.LeavePolicies;

public class RestoreLeavePolicyTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RestoreLeavePolicy_SoftDeleted_Succeeds()
    {
        var policyId = Guid.NewGuid();
        var policyToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var policy = new LeavePolicy
            {
                Id = policyId,
                OrganizationId = DefaultOrganizationId,
                Type = LeavePolicyType.Parental,
                AccrualRate = 1.0m,
                Frequency = AccrualFrequency.Yearly,
                MaxBalance = 90,
                MaxCarryForward = 0,
                ResetMonth = 1,
                DeletedAt = DateTime.UtcNow
            };
            db.LeavePolicies.Add(policy);
            await db.SaveChangesAsync();
            policyToken = policy.xmin.ToString();
        });

        var req = new RestoreLeavePolicyRequest { Id = policyId };
        var client = CreateIdempotentClient(policyToken);

        var (rsp, _) =
            await client.POSTAsync<RestoreLeavePolicyEndpoint, RestoreLeavePolicyRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var restored = await FindEntityAsync<LeavePolicy>(policyId);
        restored.ShouldNotBeNull();
        restored.DeletedAt.ShouldBeNull();
        restored.Type.ShouldBe(LeavePolicyType.Parental);
    }

    [Fact]
    public async Task RestoreLeavePolicy_DuplicateActivePolicyExists_ReturnsConflict()
    {
        var policyId = Guid.NewGuid();
        var policyToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            // Active policy of same type/branch
            db.LeavePolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    Type = LeavePolicyType.Flexible,
                    AccrualRate = 1.0m,
                    Frequency = AccrualFrequency.Monthly,
                    MaxBalance = 10,
                    MaxCarryForward = 0,
                    ResetMonth = 1
                });

            // Deleted policy of same type/branch
            var deletedPolicy = new LeavePolicy
            {
                Id = policyId,
                OrganizationId = DefaultOrganizationId,
                Type = LeavePolicyType.Flexible,
                AccrualRate = 1.0m,
                Frequency = AccrualFrequency.Monthly,
                MaxBalance = 10,
                MaxCarryForward = 0,
                ResetMonth = 1,
                DeletedAt = DateTime.UtcNow
            };
            db.LeavePolicies.Add(deletedPolicy);
            await db.SaveChangesAsync();
            policyToken = deletedPolicy.xmin.ToString();
        });

        var req = new RestoreLeavePolicyRequest { Id = policyId };
        var client = CreateIdempotentClient(policyToken);

        var (rsp, _) =
            await client.POSTAsync<RestoreLeavePolicyEndpoint, RestoreLeavePolicyRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("already exists");
    }

    [Fact]
    public async Task RestoreLeavePolicy_NonExistent_ReturnsNotFound()
    {
        var req = new RestoreLeavePolicyRequest { Id = Guid.NewGuid() };
        var client = CreateIdempotentClient("99999");

        var (rsp, _) =
            await client.POSTAsync<RestoreLeavePolicyEndpoint, RestoreLeavePolicyRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}