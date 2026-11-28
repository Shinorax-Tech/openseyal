using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Leave;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.LeavePolicies;

public sealed class GrantStatutoryEarnedLeaveTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GrantRejectsAStaleCoverageVersionAndAcceptsTheCurrentVersion()
    {
        var start = new DateOnly(2024, 1, 1);
        var prior = new EarnedLeaveCoverage
        {
            OrganizationId = DefaultOrganizationId, EffectiveFrom = start,
            Regime = EarnedLeaveRegime.TamilNaduShops, ApprovalReference = "Reviewed default"
        };
        var current = new EarnedLeaveCoverage
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, EffectiveFrom = start,
            Regime = EarnedLeaveRegime.TamilNaduShops, ReviewedTamilNaduServiceStart = start,
            ApprovalReference = "Reviewed employee exception"
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.EarnedLeaveCoverages.AddRange(prior, current);
            await db.SaveChangesAsync();
        });

        var request = new GrantStatutoryEarnedLeaveRequest
        {
            EmployeeId = DefaultEmployeeId, ExpectedCoverageId = prior.Id, Through = start.AddYears(1),
            ReviewReference = "Reviewed assessment", ReviewedTamilNaduServiceStart = start
        };
        var (stale, _) = await CreateIdempotentClient()
                             .POSTAsync<GrantStatutoryEarnedLeaveEndpoint, GrantStatutoryEarnedLeaveRequest,
                                 ProblemDetails>(request);
        stale.StatusCode.ShouldBe(HttpStatusCode.Conflict, await stale.Content.ReadAsStringAsync());

        var (posted, grant) = await CreateIdempotentClient()
                                  .POSTAsync<GrantStatutoryEarnedLeaveEndpoint, GrantStatutoryEarnedLeaveRequest,
                                      GrantStatutoryEarnedLeaveResponse>(
                                      request with { ExpectedCoverageId = current.Id });
        posted.StatusCode.ShouldBe(HttpStatusCode.Created, await posted.Content.ReadAsStringAsync());
        grant!.CoverageId.ShouldBe(current.Id);
        grant.GrantedDays.ShouldBe(12m);
    }
}