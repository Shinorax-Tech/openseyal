using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.SalaryRevisions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.SalaryRevisions;

public class RejectSalaryRevisionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RejectSalaryRevision_ValidPending_RejectsSuccessfully()
    {
        var revisionId = Guid.Empty;
        var token = string.Empty;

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
            token = ConcurrencyTokenHelper.ToHeader(revision.xmin);
        });

        var req = new RejectSalaryRevisionRequest { Id = revisionId, IfMatch = token };
        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.POSTAsync<RejectSalaryRevisionEndpoint, RejectSalaryRevisionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var rejectedRev = await FindEntityAsync<SalaryRevision>(revisionId);
        rejectedRev.ShouldNotBeNull();
        rejectedRev.RevisionStatus.ShouldBe(RevisionStatus.Rejected);
    }

    [Fact]
    public async Task RejectSalaryRevision_NonPending_ReturnsConflict()
    {
        var revisionId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var revision = new SalaryRevision
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                EffectiveFrom = new(2025, 6, 1), PayoutMonth = new(2025, 6, 30),
                RevisedCtc = 150000m, RevisionStatus = RevisionStatus.Approved
            };
            db.SalaryRevisions.Add(revision);
            await db.SaveChangesAsync();

            revisionId = revision.Id;
            token = ConcurrencyTokenHelper.ToHeader(revision.xmin);
        });

        var req = new RejectSalaryRevisionRequest { Id = revisionId, IfMatch = token };
        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.POSTAsync<RejectSalaryRevisionEndpoint, RejectSalaryRevisionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }
}