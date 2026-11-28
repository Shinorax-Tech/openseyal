using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.SalaryRevisions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.SalaryRevisions;

public class GetSalaryRevisionsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetSalaryRevisions_FilteringViaGridify_Succeeds()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var pendingRev = new SalaryRevision
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = new(2025, 6, 1), PayoutMonth = new(2025, 6, 30),
                RevisedCtc = 150000m, RevisionStatus = RevisionStatus.Pending
            };
            var approvedRev = new SalaryRevision
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = new(2025, 7, 1), PayoutMonth = new(2025, 7, 31),
                RevisedCtc = 160000m, RevisionStatus = RevisionStatus.Approved
            };

            await db.SalaryRevisions.AddRangeAsync(pendingRev, approvedRev);
            await db.SaveChangesAsync();
        });

        var req = new GetSalaryRevisionsRequest { Filter = "revisionStatus=Pending" };

        var client = CreateClient();
        var (rsp, res) =
            await client
                .GETAsync<GetSalaryRevisionsEndpoint, GetSalaryRevisionsRequest, Paging<SalaryRevisionResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);
        res.Data.First().RevisionStatus.ShouldBe(RevisionStatus.Pending);
        res.Data.First().RevisedCtc.ShouldBe(150000m);
    }
}