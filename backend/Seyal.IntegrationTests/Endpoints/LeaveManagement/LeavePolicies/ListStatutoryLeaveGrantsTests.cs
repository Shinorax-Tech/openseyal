using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities.Leave;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.LeavePolicies;

public sealed class ListStatutoryLeaveGrantsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task FindsProtectedLotsForAnEmployee()
    {
        var date = new DateOnly(2025, 12, 31);
        await ExecuteDbContextAsync(async db =>
        {
            db.StatutoryLeaveLots.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    Coverage = new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = date,
                        Regime = EarnedLeaveRegime.OshCode
                    },
                    PeriodStart = date, AvailableFrom = date, AssessmentThrough = date,
                    RemainingDays = 2m, ProtectedRefusal = true
                });
            await db.SaveChangesAsync();
        });

        var (response, grants) = await CreateClient()
                                     .GETAsync<ListStatutoryLeaveGrantsEndpoint, EarnedLeaveDirectoryRequest,
                                         Paging<StatutoryLeaveGrantListItem>>(
                                         new() { Filter = $"EmployeeId={DefaultEmployeeId},ProtectedRefusal=true" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var grant = grants!.Data.ShouldHaveSingleItem();
        grant.SourceRegime.ShouldBe(EarnedLeaveRegime.OshCode);
        grant.RemainingDays.ShouldBe(2m);
        grant.ProtectedRefusal.ShouldBeTrue();
    }
}