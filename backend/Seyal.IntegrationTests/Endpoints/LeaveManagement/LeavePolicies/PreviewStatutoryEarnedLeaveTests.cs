using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Leave;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.LeavePolicies;

public sealed class PreviewStatutoryEarnedLeaveTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task TamilNaduPreviewResolvesTheEmployeeOverrideOverTheBranchDefault()
    {
        var start = new DateOnly(2024, 1, 1);
        var coverage = new EarnedLeaveCoverage
        {
            OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, EmployeeId = DefaultEmployeeId,
            EffectiveFrom = start, Regime = EarnedLeaveRegime.TamilNaduShops,
            ReviewedTamilNaduServiceStart = start, ApprovalReference = "Reviewed employee exception"
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.EarnedLeaveCoverages.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, EffectiveFrom = start,
                    Regime = EarnedLeaveRegime.OrganizationOnly
                });
            db.EarnedLeaveCoverages.Add(coverage);
            await db.SaveChangesAsync();
        });

        var (response, preview) = await CreateIdempotentClient()
                                      .POSTAsync<PreviewStatutoryEarnedLeaveEndpoint, PreviewStatutoryEarnedLeaveRequest
                                          ,
                                          PreviewStatutoryEarnedLeaveResponse>(
                                          new()
                                          {
                                              BranchId = DefaultBranchId, EmployeeId = DefaultEmployeeId,
                                              Through = start.AddYears(1),
                                              TamilNaduContinuousServiceStart = start
                                          });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        preview!.Coverage.Id.ShouldBe(coverage.Id);
        preview.Osh.ShouldBeNull();
        preview.TamilNadu.ShouldNotBeNull().PeriodGrantDays.ShouldBe(12m);
    }
}