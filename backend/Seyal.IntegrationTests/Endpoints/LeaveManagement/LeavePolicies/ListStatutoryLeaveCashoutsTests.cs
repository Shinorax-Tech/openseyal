using System.Net;
using System.Text.Json;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Leave;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.LeavePolicies;

public sealed class ListStatutoryLeaveCashoutsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ListsOnlyQuotesMatchingThePayrollBranchAndState()
    {
        var date = new DateOnly(2025, 12, 31);
        await ExecuteDbContextAsync(async db =>
        {
            var coverage = new EarnedLeaveCoverage
            {
                OrganizationId = DefaultOrganizationId, EffectiveFrom = date, Regime = EarnedLeaveRegime.OshCode
            };
            db.StatutoryLeaveCashouts.AddRange(
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, EmployeeId = DefaultEmployeeId,
                    Coverage = coverage, AsOf = date, Kind = StatutoryLeaveCashoutKind.YearEndExcess,
                    State = StatutoryLeaveCashoutState.Approved, Days = 2m, PayoutAmount = 2000m
                },
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, EmployeeId = DefaultEmployeeId,
                    Coverage = coverage, AsOf = date, Kind = StatutoryLeaveCashoutKind.YearEndExcess,
                    State = StatutoryLeaveCashoutState.Released, Days = 1m, PayoutAmount = 1000m
                });
            await db.SaveChangesAsync();
        });

        var (response, quotes) = await CreateClient()
                                     .GETAsync<ListStatutoryLeaveCashoutsEndpoint, EarnedLeaveDirectoryRequest,
                                         Paging<StatutoryLeaveCashoutListItem>>(
                                         new() { Filter = $"BranchId={DefaultBranchId},State=Approved" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        var quote = quotes!.Data.ShouldHaveSingleItem();
        quote.State.ShouldBe(StatutoryLeaveCashoutState.Approved);
        quote.PayoutAmount.ShouldBe(2000m);
    }

    [Fact]
    public async Task ExcludesQuotesOutsideEitherPermissionScope()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var date = new DateOnly(2025, 12, 31);
            db.StatutoryLeaveCashouts.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, EmployeeId = DefaultEmployeeId,
                    Coverage = new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = date, Regime = EarnedLeaveRegime.OshCode
                    },
                    AsOf = date, State = StatutoryLeaveCashoutState.Approved, Days = 1m, PayoutAmount = 1000m
                });
            await db.SaveChangesAsync();
        });

        using var client = CreateClient(c =>
        {
            PermissionScopeClaim[] scopes =
            [
                new(AppPermissions.LeavesManage, false, [DefaultBranchId]),
                new(AppPermissions.PayrollRun, false, [Guid.NewGuid()])
            ];
            c.DefaultRequestHeaders.Add("X-Test-Permissions", string.Join(',', scopes.Select(s => s.Permission)));
            c.DefaultRequestHeaders.Add("X-Test-PermissionScopes", JsonSerializer.Serialize(scopes));
        });
        var (response, quotes) = await client
                                     .GETAsync<ListStatutoryLeaveCashoutsEndpoint, EarnedLeaveDirectoryRequest,
                                         Paging<StatutoryLeaveCashoutListItem>>(new());

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        quotes!.Count.ShouldBe(0);
    }
}