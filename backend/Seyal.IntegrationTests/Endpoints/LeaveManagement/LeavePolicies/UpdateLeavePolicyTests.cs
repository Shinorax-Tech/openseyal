using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.LeavePolicies;

public class UpdateLeavePolicyTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateLeavePolicy_CannotConvertToEarnedLeave()
    {
        var policy = new LeavePolicy { OrganizationId = DefaultOrganizationId, Type = LeavePolicyType.Sick };
        await ExecuteDbContextAsync(async db =>
        {
            db.LeavePolicies.Add(policy);
            await db.SaveChangesAsync();
        });

        var (response, _) = await CreateIdempotentClient()
                                .PATCHAsync<UpdateLeavePolicyEndpoint, UpdateLeavePolicyRequest, ProblemDetails>(
                                    new()
                                    {
                                        Id = policy.Id, IfMatch = $"\"{policy.xmin}\"", Type = (int)LeaveType.Earned
                                    });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        await ExecuteDbContextAsync(db =>
        {
            db.LeavePolicies.Single(p => p.Id == policy.Id).Type.ShouldBe(LeavePolicyType.Sick);

            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task UpdateLeavePolicy_ValidRequest_UpdatesPolicy()
    {
        // Arrange
        var policyId = Guid.NewGuid();
        var xminToken = string.Empty;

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
            xminToken = $"\"{policy.xmin}\"";
        });

        var req = new UpdateLeavePolicyRequest
        {
            Id = policyId,
            IfMatch = xminToken,
            Type = LeavePolicyType.Casual,
            AccrualRate = 2.0m,
            Frequency = AccrualFrequency.Monthly,
            MaxBalance = 40,
            MaxCarryForward = 10,
            ResetMonth = 4
        };

        var client = CreateIdempotentClient();

        // Act
        var (rsp, res) =
            await client.PATCHAsync<UpdateLeavePolicyEndpoint, UpdateLeavePolicyRequest, LeavePolicyResponse>(req);

        // Assert
        rsp.IsSuccessStatusCode.ShouldBeTrue();
        res.ShouldNotBeNull();
        res!.Id.ShouldBe(policyId);
        res.AccrualRate.ShouldBe(2.0m);
        res.MaxBalance.ShouldBe(40);
        res.MaxCarryForward.ShouldBe(10);
        res.ResetMonth.ShouldBe(4);
        res.ConcurrencyToken.ShouldNotBe(xminToken); // Token should have changed
    }

    [Fact]
    public async Task UpdateLeavePolicy_ConcurrencyConflict_ReturnsPreconditionFailed()
    {
        // Arrange
        var policyId = Guid.NewGuid();

        await ExecuteDbContextAsync(db =>
        {
            db.LeavePolicies.Add(
                new()
                {
                    Id = policyId,
                    OrganizationId = DefaultOrganizationId,
                    Type = LeavePolicyType.Sick,
                    AccrualRate = 1,
                    Frequency = AccrualFrequency.Monthly,
                    MaxBalance = 12,
                    MaxCarryForward = 0,
                    ResetMonth = 1
                });

            return db.SaveChangesAsync();
        });

        var req = new UpdateLeavePolicyRequest
        {
            Id = policyId,
            IfMatch = "\"12345\"", // Incorrect token
            Type = LeavePolicyType.Sick,
            AccrualRate = 2,
            Frequency = AccrualFrequency.Monthly,
            MaxBalance = 12,
            MaxCarryForward = 0,
            ResetMonth = 1
        };

        var client = CreateIdempotentClient();

        // Act
        var (rsp, res) =
            await client.PATCHAsync<UpdateLeavePolicyEndpoint, UpdateLeavePolicyRequest, ProblemDetails>(req);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        res.ShouldNotBeNull();
        res!.Detail.ShouldBe("The resource or a dependency changed concurrently.");
    }

    [Fact]
    public async Task UpdateLeavePolicy_NonExistent_ReturnsNotFound()
    {
        // Arrange
        var req = new UpdateLeavePolicyRequest
        {
            Id = Guid.NewGuid(),
            IfMatch = "\"12345\"",
            Type = LeavePolicyType.Casual,
            AccrualRate = 1,
            Frequency = AccrualFrequency.Monthly,
            MaxBalance = 12,
            MaxCarryForward = 0,
            ResetMonth = 1
        };

        var client = CreateIdempotentClient();

        // Act
        var (rsp, _) =
            await client.PATCHAsync<UpdateLeavePolicyEndpoint, UpdateLeavePolicyRequest, LeavePolicyResponse>(req);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}