using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.Common;
using Seyal.Features.Payroll.PayDeductions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.PayDeductions;

public class BatchDeletePayDeductionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchDeletePayDeduction_MixedValidAndInvalid_ReturnsPartialSuccess()
    {
        var deductionId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var deduction = new PayDeduction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(60)),
                Days = 0.5m,
                Reason = "Batch delete valid target"
            };
            db.PayDeductions.Add(deduction);
            await db.SaveChangesAsync();
            deductionId = deduction.Id;
        });

        var fakeId = Guid.NewGuid();

        var req = new BatchDeletePayDeductionRequest
        {
            Items =
            [
                new() { Id = deductionId, IfMatch = await GetConcurrencyTokenAsync<PayDeduction>(deductionId) },
                new() { Id = fakeId, IfMatch = "0" }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeletePayDeductionEndpoint, BatchDeletePayDeductionRequest,
                    BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(1);

        res.Successful.Any(s => s.Id == deductionId).ShouldBeTrue();

        var failure = res.Failed.First(f => f.Index == 1);
        failure.Status.ShouldBe(404);
        failure.Errors["Id"][0].ShouldContain("Not found.");

        // Verify entity is correctly filtered out of standard queries
        var hiddenDeduction = await FindEntityAsync<PayDeduction>(deductionId);
        hiddenDeduction.ShouldBeNull();

        // Verify soft-delete timestamp has been set on the database row
        var softDeleted = await FindEntityAsync<PayDeduction>(deductionId, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }
}