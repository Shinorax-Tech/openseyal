using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.LeavePolicies;

public class DeleteLeavePolicyTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteLeavePolicy_ExistingPolicy_DeletesSuccessfully()
    {
        // Arrange
        var policyId = Guid.NewGuid();
        var concurrencyToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var policy = new LeavePolicy
            {
                Id = policyId,
                OrganizationId = DefaultOrganizationId,
                Type = LeavePolicyType.Casual,
                AccrualRate = 1.0m,
                Frequency = AccrualFrequency.Monthly,
                MaxBalance = 20,
                MaxCarryForward = 5,
                ResetMonth = 1
            };
            db.LeavePolicies.Add(policy);
            await db.SaveChangesAsync();
            concurrencyToken = policy.xmin.ToString();
        });

        var req = new DeleteLeavePolicyRequest
        {
            Id = policyId,
            IfMatch = ConcurrencyTokenHelper.ToHeader(uint.Parse(concurrencyToken))
        };
        var client = CreateIdempotentClient();

        // Act
        var rsp = await client.DELETEAsync<DeleteLeavePolicyEndpoint, DeleteLeavePolicyRequest>(req);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        await ExecuteDbContextAsync(async db =>
        {
            var deletedPolicy = await db.LeavePolicies.IgnoreQueryFilters().FirstOrDefaultAsync(p => p.Id == policyId);
            deletedPolicy.ShouldNotBeNull();
            deletedPolicy.DeletedAt.ShouldNotBeNull();
        });
    }

    [Fact]
    public async Task DeleteLeavePolicy_NonExistent_ReturnsNotFound()
    {
        // Arrange
        var req = new DeleteLeavePolicyRequest
        {
            Id = Guid.NewGuid(),
            IfMatch = ConcurrencyTokenHelper.ToHeader(1)
        };
        var client = CreateIdempotentClient();

        // Act
        var rsp = await client.DELETEAsync<DeleteLeavePolicyEndpoint, DeleteLeavePolicyRequest>(req);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}