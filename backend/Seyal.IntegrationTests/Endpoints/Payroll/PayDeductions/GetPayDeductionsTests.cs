using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Features.Payroll.PayDeductions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.PayDeductions;

public class GetPayDeductionsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetPayDeductions_FilteringAndProjection_Succeeds()
    {
        var uniqueReason = $"FilterDeduction_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            db.PayDeductions.AddRange(
                new PayDeduction
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    Date = DateOnly.FromDateTime(DateTime.UtcNow),
                    Days = 0.5m, Reason = uniqueReason
                },
                new PayDeduction
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    Date = DateOnly.FromDateTime(DateTime.UtcNow),
                    Days = 1.0m, Reason = uniqueReason
                },
                new PayDeduction
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    Date = DateOnly.FromDateTime(DateTime.UtcNow),
                    Days = 0.5m, Reason = "Ignored"
                });
            await db.SaveChangesAsync();
        });

        var req = new GetPayDeductionsRequest
        {
            Filter = $"Reason={uniqueReason},Days=0.5"
        };

        var client = CreateClient();

        var (rsp, res) =
            await client.GETAsync<GetPayDeductionsEndpoint, GetPayDeductionsRequest, Paging<PayDeductionResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);
        res.Data.First().Reason.ShouldBe(uniqueReason);
        res.Data.First().Days.ShouldBe(0.5m);
    }

    [Fact]
    public async Task GetPayDeductions_IncludeDeleted_RespectsFlag()
    {
        var uniqueReason = $"DeletedDeduction_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            db.PayDeductions.AddRange(
                new PayDeduction
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    Date = DateOnly.FromDateTime(DateTime.UtcNow),
                    Days = 1.0m, Reason = uniqueReason
                },
                new PayDeduction
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    Date = DateOnly.FromDateTime(DateTime.UtcNow),
                    Days = 1.0m, Reason = uniqueReason, DeletedAt = DateTime.UtcNow
                });
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        // Without IncludeDeleted
        var reqActive = new GetPayDeductionsRequest { Filter = $"Reason={uniqueReason}" };
        var (rspActive, resActive) =
            await client.GETAsync<GetPayDeductionsEndpoint, GetPayDeductionsRequest, Paging<PayDeductionResponse>>(
                reqActive);

        rspActive.StatusCode.ShouldBe(HttpStatusCode.OK);
        resActive.ShouldNotBeNull();
        resActive.Data.Count().ShouldBe(1);

        // With IncludeDeleted
        var reqDeleted = new GetPayDeductionsRequest { Filter = $"Reason={uniqueReason}", IncludeDeleted = true };
        var (rspDeleted, resDeleted) =
            await client.GETAsync<GetPayDeductionsEndpoint, GetPayDeductionsRequest, Paging<PayDeductionResponse>>(
                reqDeleted);

        rspDeleted.StatusCode.ShouldBe(HttpStatusCode.OK);
        resDeleted.ShouldNotBeNull();
        resDeleted.Data.Count().ShouldBe(2);
    }
}