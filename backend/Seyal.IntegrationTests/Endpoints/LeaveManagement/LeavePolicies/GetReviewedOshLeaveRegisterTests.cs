using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Leave;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.LeavePolicies;

public sealed class GetReviewedOshLeaveRegisterTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ReturnsThePublishedPageAndVersionForARevision()
    {
        const int year = 2026;
        await ExecuteDbContextAsync(async db =>
        {
            db.EarnedLeaveCoverages.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = new(year, 1, 1),
                    Regime = EarnedLeaveRegime.OshCode,
                    AppropriateGovernment = OshAppropriateGovernment.Central, ApprovalReference = "Reviewed profile"
                });
            await db.SaveChangesAsync();
        });
        var request = new PublishOshLeaveRegisterRequest
        {
            EmployeeId = DefaultEmployeeId, Year = year, BranchId = DefaultBranchId, WorkerRegisterNumber = "W-32",
            FatherName = "Parent", ReviewReference = "Register review", Rows = [new() { Remarks = "Reviewed absence" }]
        };
        var (created, published) = await CreateIdempotentClient()
                                       .POSTAsync<PublishOshLeaveRegisterEndpoint, PublishOshLeaveRegisterRequest,
                                           OshLeaveRegisterResponse>(request);
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());

        var reviewed = (await CreateClient().GetFromJsonAsync<OshLeaveRegisterResponse>(
                            created.Headers.Location.ShouldNotBeNull())).ShouldNotBeNull();
        reviewed.Id.ShouldBe(published!.Id);
        reviewed.BranchId.ShouldBe(DefaultBranchId);
        reviewed.ConcurrencyToken.ShouldBe(published.ConcurrencyToken);
        reviewed.Rows.ShouldHaveSingleItem().Remarks.ShouldBe("Reviewed absence");

        using var editor = CreateIdempotentClient(reviewed.ConcurrencyToken);
        var (revised, revision) = await editor
                                      .POSTAsync<PublishOshLeaveRegisterEndpoint, PublishOshLeaveRegisterRequest,
                                          OshLeaveRegisterResponse>(
                                          request with { ReviewReference = "Revised register review" });
        revised.StatusCode.ShouldBe(HttpStatusCode.Created, await revised.Content.ReadAsStringAsync());
        revision!.Revision.ShouldBe(2);
        revision.ConcurrencyToken.ShouldNotBe(reviewed.ConcurrencyToken);
    }
}