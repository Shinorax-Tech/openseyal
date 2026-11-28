using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Branches;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Branches;

public class RestoreBranchTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RestoreBranch_SoftDeletedBranch_Succeeds()
    {
        var branchId = Guid.Empty;
        uint token = 0;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId, Name = "To Restore", Code = $"RST-{Guid.NewGuid():N}"[..10],
                DeletedAt = DateTime.UtcNow
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
            branchId = branch.Id;
            token = branch.xmin;
        });

        var request = new RestoreBranchRequest { Id = branchId };
        var client = CreateIdempotentClient(token.ToString());

        var (rsp, res) = await client.POSTAsync<RestoreBranchEndpoint, RestoreBranchRequest, BranchResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.EmployeeCodePattern.ShouldBe("{BRANCH_CODE}-{SEQ:4}");

        var restored = await FindEntityAsync<Branch>(branchId);
        restored.ShouldNotBeNull();
        restored.DeletedAt.ShouldBeNull();
    }

    [Fact]
    public async Task RestoreBranch_OldHq_DemotesSafelyIfHqAlreadyExists()
    {
        var deletedHqId = Guid.Empty;
        uint deletedToken = 0;

        await ExecuteDbContextAsync(async db =>
        {
            var deletedHq = new Branch
            {
                OrganizationId = DefaultOrganizationId, Name = "Old HQ", Code = "OLD-HQ", IsHq = true,
                DeletedAt = DateTime.UtcNow
            };

            db.Branches.Add(deletedHq);
            await db.SaveChangesAsync();

            deletedHqId = deletedHq.Id;
            deletedToken = deletedHq.xmin;
        });

        var request = new RestoreBranchRequest { Id = deletedHqId };

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
            c.DefaultRequestHeaders.Add("If-Match", ConcurrencyTokenHelper.ToHeader(deletedToken));
        });

        var (rsp, _) = await client.POSTAsync<RestoreBranchEndpoint, RestoreBranchRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var restoredOldHq =
            await ExecuteDbContextAsync(async db
                => await db.Branches.AsNoTracking().FirstAsync(b => b.Id == deletedHqId));
        var verifyActiveHq =
            await ExecuteDbContextAsync(async db
                => await db.Branches.AsNoTracking().FirstAsync(b => b.Id == DefaultBranchId));

        restoredOldHq.IsHq.ShouldBeFalse();
        verifyActiveHq.IsHq.ShouldBeTrue();
    }
}