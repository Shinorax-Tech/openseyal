using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Branches.Overrides;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Branches;

public class GetBranchOverridesTests(SeyalAppFixture app) : SeyalTestBase(app)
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
    public async Task GetBranchOverrides_ExistingBranch_ReturnsOverridesAndOk()
    {
        var branchId = await CreateBranchAsync();
        var client = CreateClient();

        var (rsp, res) =
            await client.GETAsync<GetBranchOverridesEndpoint, GetBranchOverridesRequest, BranchOverridesResponse>(
                new() { Id = branchId });

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.BranchId.ShouldBe(branchId);
        res.ConcurrencyToken.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetBranchOverrides_NonExistingBranch_ReturnsNotFound()
    {
        var client = CreateClient();

        var (rsp, _) = await client.GETAsync<GetBranchOverridesEndpoint, GetBranchOverridesRequest, EmptyResponse>(
                           new() { Id = Guid.NewGuid() });

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}