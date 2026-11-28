using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.Payroll.PayDeductions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.PayDeductions;

public class DeletePayDeductionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task DeletePayDeduction_ValidId_SoftDeletesSuccessfully()
    {
        var deductionId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var deduction = new PayDeduction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(50)),
                Days = 1.0m,
                Reason = "To be deleted"
            };
            db.PayDeductions.Add(deduction);
            await db.SaveChangesAsync();
            deductionId = deduction.Id;
        });

        var req = new DeletePayDeductionRequest { Id = deductionId };
        var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<PayDeduction>(deductionId));

        var (rsp, _) =
            await client.DELETEAsync<DeletePayDeductionEndpoint, DeletePayDeductionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        // Verify entity is correctly filtered out of standard queries
        var hiddenDeduction = await FindEntityAsync<PayDeduction>(deductionId);
        hiddenDeduction.ShouldBeNull();

        // Verify soft-delete timestamp has been set on the database row
        var softDeletedDeduction = await FindEntityAsync<PayDeduction>(deductionId, true);
        softDeletedDeduction.ShouldNotBeNull();
        softDeletedDeduction.DeletedAt.ShouldNotBeNull();
    }
}