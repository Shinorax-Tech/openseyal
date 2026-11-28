using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.LeavePolicies;

public sealed class ListEarnedLeaveBenefitScheduleVersionsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ListsBranchInheritanceAlongsidePublishedTerms()
    {
        var future = new DateOnly(2090, 1, 1);
        await ExecuteDbContextAsync(async db =>
        {
            db.EarnedLeaveBenefitSchedules.AddRange(
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, EffectiveFrom = future,
                    CreditDays = 2m
                },
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                    EffectiveFrom = future.AddMonths(1),
                    InheritOrganization = true
                });
            await db.SaveChangesAsync();
        });

        var (response, versions) = await CreateClient()
                                       .GETAsync<ListEarnedLeaveBenefitScheduleVersionsEndpoint,
                                           EarnedLeaveDirectoryRequest,
                                           Paging<EarnedLeaveBenefitScheduleResponse>>(
                                           new() { Filter = $"BranchId={DefaultBranchId}" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var rows = versions!.Data.ToArray();
        rows.Length.ShouldBe(2);
        rows[0].Terms.ShouldBeNull();
        rows[1].Terms.ShouldNotBeNull().CreditDays.ShouldBe(2m);
    }
}