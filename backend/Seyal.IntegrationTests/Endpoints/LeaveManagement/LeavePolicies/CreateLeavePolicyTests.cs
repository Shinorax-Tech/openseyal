using System.Net;
using FastEndpoints;
using Seyal.Domain.Enums;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.LeavePolicies;

public class CreateLeavePolicyTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateLeavePolicy_EarnedLeaveReturnsBadRequest()
    {
        var (response, result) = await CreateIdempotentClient()
                                     .POSTAsync<CreateLeavePolicyEndpoint, CreateLeavePolicyRequest, ProblemDetails>(
                                         new() { Type = (int)LeaveType.Earned });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        result!.Errors.ShouldContain(e => e.Name.Equals("Type", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task CreateLeavePolicy_ValidRequest_CreatesPolicy()
    {
        // Arrange
        var req = new CreateLeavePolicyRequest
        {
            Type = LeavePolicyType.Casual,
            AccrualRate = 1.5m,
            Frequency = AccrualFrequency.Monthly,
            MaxBalance = 30,
            MaxCarryForward = 10,
            ResetMonth = 4
        };

        var client = CreateIdempotentClient();

        // Act
        var (rsp, res) =
            await client.POSTAsync<CreateLeavePolicyEndpoint, CreateLeavePolicyRequest, LeavePolicyResponse>(req);

        // Assert
        rsp.IsSuccessStatusCode.ShouldBeTrue();
        res.ShouldNotBeNull();
        res!.Id.ShouldNotBe(Guid.Empty);
        res.Type.ShouldBe(LeavePolicyType.Casual);
        res.AccrualRate.ShouldBe(1.5m);
        res.Frequency.ShouldBe(AccrualFrequency.Monthly);
        res.MaxBalance.ShouldBe(30);
        res.MaxCarryForward.ShouldBe(10);
        res.ResetMonth.ShouldBe(4);
        res.ConcurrencyToken.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task CreateLeavePolicy_DuplicateType_ReturnsBadRequest()
    {
        // Arrange
        await ExecuteDbContextAsync(db =>
        {
            db.LeavePolicies.Add(
                new()
                {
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

        var req = new CreateLeavePolicyRequest
        {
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
            await client.POSTAsync<CreateLeavePolicyEndpoint, CreateLeavePolicyRequest, ProblemDetails>(req);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        res.ShouldNotBeNull();
        res!.Errors.ShouldContain(e => e.Reason.Contains("already exists"));
        rsp.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        res.Status.ShouldBe(400);
        res.Detail.ShouldBe("A leave policy for this type and branch already exists.");
    }

    [Fact]
    public async Task CreateLeavePolicy_InvalidBranch_ReturnsBadRequest()
    {
        // Arrange
        var req = new CreateLeavePolicyRequest
        {
            BranchId = Guid.NewGuid(), // Non-existent branch
            Type = LeavePolicyType.Casual,
            AccrualRate = 1,
            Frequency = AccrualFrequency.Monthly,
            MaxBalance = 12,
            MaxCarryForward = 0,
            ResetMonth = 1
        };

        var client = CreateIdempotentClient();

        // Act
        var (rsp, res) =
            await client.POSTAsync<CreateLeavePolicyEndpoint, CreateLeavePolicyRequest, ProblemDetails>(req);

        // Assert
        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        res.ShouldNotBeNull();
        rsp.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        res!.Errors.ShouldHaveSingleItem().Name.Equals("BranchId", StringComparison.OrdinalIgnoreCase).ShouldBeTrue();
        res.Detail.ShouldBe("Invalid branch selected.");

        var (retry, retryProblem) =
            await client.POSTAsync<CreateLeavePolicyEndpoint, CreateLeavePolicyRequest, ProblemDetails>(req);
        retry.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        retryProblem.Detail.ShouldBe(res.Detail);
        retryProblem.Errors.ShouldHaveSingleItem().Name.ShouldBe(res.Errors.Single().Name);
    }
}