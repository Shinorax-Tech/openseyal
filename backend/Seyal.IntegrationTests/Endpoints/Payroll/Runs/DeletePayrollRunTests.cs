using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Runs;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Runs;

public class DeletePayrollRunTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeletePayrollRun_DraftRun_DeletesSuccessfully()
    {
        var runId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var run = new PayrollRun
            {
                BranchId = DefaultBranchId,
                OrganizationId = DefaultOrganizationId, Status = PayrollRunStatus.Draft,
                PayPeriodStart = new(2025, 7, 1), PayPeriodEnd = new(2025, 7, 31)
            };
            db.PayrollRuns.Add(run);
            await db.SaveChangesAsync();

            runId = run.Id;
        });

        var req = new DeletePayrollRunRequest { Id = runId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<PayrollRun>(runId));

        var (rsp, _) = await client.DELETEAsync<DeletePayrollRunEndpoint, DeletePayrollRunRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        var deleted = await FindEntityAsync<PayrollRun>(runId);
        deleted.ShouldBeNull();
    }

    [Fact]
    public async Task DeletePayrollRun_GeneratedRun_ReturnsConflict()
    {
        var runId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var run = new PayrollRun
            {
                BranchId = DefaultBranchId,
                OrganizationId = DefaultOrganizationId, Status = PayrollRunStatus.Generated,
                PayPeriodStart = new(2025, 8, 1), PayPeriodEnd = new(2025, 8, 31)
            };
            db.PayrollRuns.Add(run);
            await db.SaveChangesAsync();

            runId = run.Id;
        });

        var req = new DeletePayrollRunRequest { Id = runId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<PayrollRun>(runId));

        var (rsp, _) = await client.DELETEAsync<DeletePayrollRunEndpoint, DeletePayrollRunRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Cannot delete a payroll run in Generated status");
    }
}