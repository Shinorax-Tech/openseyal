using System.Net;
using FastEndpoints;
using Gridify;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.Runs;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Runs;

public class GetPayrollRunsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetPayrollRuns_Filtering_Succeeds()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Currency = CurrencyCode.INR;
            await db.PayrollRuns.AddRangeAsync(
                new PayrollRun
                {
                    BranchId = DefaultBranchId,
                    OrganizationId = DefaultOrganizationId, Status = PayrollRunStatus.Paid,
                    PayPeriodStart = new(2025, 4, 1), PayPeriodEnd = new(2025, 4, 30)
                },
                new PayrollRun
                {
                    BranchId = DefaultBranchId,
                    OrganizationId = DefaultOrganizationId, Status = PayrollRunStatus.Paid,
                    PayPeriodStart = new(2025, 5, 1), PayPeriodEnd = new(2025, 5, 31)
                },
                new PayrollRun
                {
                    BranchId = DefaultBranchId,
                    OrganizationId = DefaultOrganizationId, Status = PayrollRunStatus.Draft,
                    PayPeriodStart = new(2025, 6, 1), PayPeriodEnd = new(2025, 6, 30)
                });
            await db.SaveChangesAsync();
        });

        var req = new GetPayrollRunsRequest
        {
            Filter = "Status=Draft"
        };

        var client = CreateClient();
        var (rsp, res) =
            await client.GETAsync<GetPayrollRunsEndpoint, GetPayrollRunsRequest, Paging<PayrollRunResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.ShouldAllBe(p => p.Currency == CurrencyCode.INR);
        res.Data.ShouldAllBe(r => r.Status == PayrollRunStatus.Draft);
    }
}