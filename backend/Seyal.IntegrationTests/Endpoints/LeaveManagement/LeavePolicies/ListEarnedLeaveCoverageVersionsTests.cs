using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities.Leave;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.LeavePolicies;

public sealed class ListEarnedLeaveCoverageVersionsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ListsFutureAndInheritanceVersionsForTheSelectedScope()
    {
        var future = new DateOnly(2090, 1, 1);
        await ExecuteDbContextAsync(async db =>
        {
            db.EarnedLeaveCoverages.AddRange(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = future,
                    Regime = EarnedLeaveRegime.OrganizationOnly
                },
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, EffectiveFrom = future,
                    Regime = EarnedLeaveRegime.OrganizationOnly
                },
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                    EffectiveFrom = future.AddMonths(1),
                    Regime = EarnedLeaveRegime.InheritOrganization
                });
            await db.SaveChangesAsync();
        });

        var (response, versions) = await CreateClient()
                                       .GETAsync<ListEarnedLeaveCoverageVersionsEndpoint, EarnedLeaveDirectoryRequest,
                                           Paging<EarnedLeaveCoverageResponse>>(
                                           new() { Filter = $"BranchId={DefaultBranchId}", PageSize = 1 });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        versions!.Count.ShouldBe(2);
        versions.Data.ShouldHaveSingleItem().Regime.ShouldBe(EarnedLeaveRegime.InheritOrganization);
    }
}