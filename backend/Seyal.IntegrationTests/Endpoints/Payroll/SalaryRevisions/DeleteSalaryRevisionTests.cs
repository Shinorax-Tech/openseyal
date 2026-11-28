using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.SalaryRevisions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.SalaryRevisions;

public class DeleteSalaryRevisionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeleteSalaryRevision_ValidPending_DeletesSuccessfully()
    {
        var revisionId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var revision = new SalaryRevision
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = new(2025, 6, 1), PayoutMonth = new(2025, 6, 30),
                RevisedCtc = 150000m, RevisionStatus = RevisionStatus.Pending
            };
            db.SalaryRevisions.Add(revision);
            await db.SaveChangesAsync();

            revisionId = revision.Id;
        });

        var req = new DeleteSalaryRevisionRequest { Id = revisionId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<SalaryRevision>(revisionId));

        var (rsp, _) =
            await client.DELETEAsync<DeleteSalaryRevisionEndpoint, DeleteSalaryRevisionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deletedRev = await FindEntityAsync<SalaryRevision>(revisionId);
        deletedRev.ShouldBeNull(); // Soft deleted or physically removed
    }

    [Fact]
    public async Task DeleteSalaryRevision_ApprovedRevision_ReturnsConflict()
    {
        var revisionId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var revision = new SalaryRevision
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = new(2025, 6, 1), PayoutMonth = new(2025, 6, 30),
                RevisedCtc = 150000m, RevisionStatus = RevisionStatus.Approved // Status Approved
            };
            db.SalaryRevisions.Add(revision);
            await db.SaveChangesAsync();

            revisionId = revision.Id;
        });

        var req = new DeleteSalaryRevisionRequest { Id = revisionId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<SalaryRevision>(revisionId));

        var (rsp, _) =
            await client.DELETEAsync<DeleteSalaryRevisionEndpoint, DeleteSalaryRevisionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("already modified the employee's salary timeline");
    }
}