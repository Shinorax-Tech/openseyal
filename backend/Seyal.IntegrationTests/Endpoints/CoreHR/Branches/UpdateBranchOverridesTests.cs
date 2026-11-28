using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Branches.Overrides;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Branches;

public class UpdateBranchOverridesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private async Task<Guid> CreateBranchAsync()
    {
        var branchId = Guid.NewGuid();
        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                Id = branchId,
                OrganizationId = DefaultOrganizationId,
                Name = $"Branch_{Guid.NewGuid():N}",
                Code = $"COD_{Guid.NewGuid():N}"[..10]
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
        });

        return branchId;
    }

    [Fact]
    public async Task UpdateBranchOverrides_ValidRequest_UpdatesOverridesAndReturnsOk()
    {
        var branchId = await CreateBranchAsync();

        // First get the branch to grab the concurrency token
        var client = CreateClient();
        var (_, initialRes) =
            await client.GETAsync<GetBranchOverridesEndpoint, GetBranchOverridesRequest, BranchOverridesResponse>(
                new() { Id = branchId });

        var formattedIfMatch = $"\"{initialRes.ConcurrencyToken}\"";

        var updateReq = new UpdateBranchOverridesRequest
        {
            Id = branchId,
            IfMatch = formattedIfMatch,
            Overrides = new()
            {
                { "EmployeeInvited", new() { Email = false, PushApi = true, Sms = true, WhatsApp = false } },
                { "LeaveRequested", new() { Email = true, PushApi = false, Sms = false, WhatsApp = true } }
            }
        };

        var idempotentClient = CreateIdempotentClient(formattedIfMatch);
        var (rsp, res) =
            await idempotentClient
                .PATCHAsync<UpdateBranchOverridesEndpoint, UpdateBranchOverridesRequest, BranchOverridesResponse>(
                    updateReq);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        // Verify the updates persist
        var (_, finalRes) =
            await client.GETAsync<GetBranchOverridesEndpoint, GetBranchOverridesRequest, BranchOverridesResponse>(
                new() { Id = branchId });

        finalRes.Overrides.ShouldContainKey("EmployeeInvited");
        finalRes.Overrides["EmployeeInvited"].Email.ShouldBeFalse();
        finalRes.Overrides["EmployeeInvited"].PushApi.ShouldBeTrue();
        finalRes.Overrides["EmployeeInvited"].Sms.ShouldBeTrue();
        finalRes.Overrides["EmployeeInvited"].WhatsApp.ShouldBeFalse();

        finalRes.Overrides.ShouldContainKey("LeaveRequested");
        finalRes.Overrides["LeaveRequested"].Email.ShouldBeTrue();
        finalRes.Overrides["LeaveRequested"].PushApi.ShouldBeFalse();
    }

    [Fact]
    public async Task UpdateBranchOverrides_InvalidEventKeys_ReturnsBadRequest()
    {
        var branchId = await CreateBranchAsync();
        var client = CreateClient();
        var (_, initialRes) =
            await client.GETAsync<GetBranchOverridesEndpoint, GetBranchOverridesRequest, BranchOverridesResponse>(
                new() { Id = branchId });

        var formattedIfMatch = $"\"{initialRes.ConcurrencyToken}\"";

        var updateReq = new UpdateBranchOverridesRequest
        {
            Id = branchId,
            IfMatch = formattedIfMatch,
            Overrides = new()
            {
                { "NotAValidEvent", new() { Email = false, PushApi = true } }
            }
        };

        var idempotentClient = CreateIdempotentClient(formattedIfMatch);
        var (rsp, _) =
            await idempotentClient
                .PATCHAsync<UpdateBranchOverridesEndpoint, UpdateBranchOverridesRequest, EmptyResponse>(updateReq);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UpdateBranchOverrides_StaleToken_ReturnsPreconditionFailed()
    {
        var branchId = await CreateBranchAsync();
        var client = CreateClient();
        var (_, initialRes) =
            await client.GETAsync<GetBranchOverridesEndpoint, GetBranchOverridesRequest, BranchOverridesResponse>(
                new() { Id = branchId });

        var staleToken = "\"999999\"";

        var updateReq = new UpdateBranchOverridesRequest
        {
            Id = branchId,
            IfMatch = staleToken,
            Overrides = new()
            {
                { "EmployeeInvited", new() { Email = false, PushApi = true } }
            }
        };

        var idempotentClient = CreateIdempotentClient(staleToken);
        var (rsp, _) =
            await idempotentClient
                .PATCHAsync<UpdateBranchOverridesEndpoint, UpdateBranchOverridesRequest, EmptyResponse>(updateReq);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task UpdateBranchOverrides_NonExistingBranch_ReturnsNotFound()
    {
        var updateReq = new UpdateBranchOverridesRequest
        {
            Id = Guid.NewGuid(),
            IfMatch = "\"12345\"",
            Overrides = new()
        };

        var idempotentClient = CreateIdempotentClient("\"12345\"");
        var (rsp, _) =
            await idempotentClient
                .PATCHAsync<UpdateBranchOverridesEndpoint, UpdateBranchOverridesRequest, EmptyResponse>(updateReq);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}