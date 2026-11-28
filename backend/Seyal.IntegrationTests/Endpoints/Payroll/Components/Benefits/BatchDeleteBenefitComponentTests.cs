using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.Components.Benefits;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Benefits;

public class BatchDeleteBenefitComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchDeleteBenefitComponent_MixedValidAndInvalid_ReturnsPartialSuccess()
    {
        var validCompId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var validComp = new BenefitComponent
            {
                OrganizationId = DefaultOrganizationId,
                BenefitName = $"Batch_Del_Ben_{Guid.NewGuid():N}",
                BenefitPlan = BenefitPlan.Nps,
                Status = ComponentStatus.Active
            };

            db.BenefitComponents.Add(validComp);
            await db.SaveChangesAsync();

            validCompId = validComp.Id;
        });

        var fakeId = Guid.NewGuid();

        var req = new BatchDeleteBenefitComponentRequest
        {
            Items =
            [
                new() { Id = validCompId, IfMatch = await GetConcurrencyTokenAsync<BenefitComponent>(validCompId) },
                new() { Id = fakeId, IfMatch = "0" }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeleteBenefitComponentEndpoint, BatchDeleteBenefitComponentRequest,
                    BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(2);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(1);

        res.Successful.Any(s => s.Id == validCompId).ShouldBeTrue();

        var notFoundFailure = res.Failed.First(f => f.Index == 1);
        notFoundFailure.Status.ShouldBe(404);
        notFoundFailure.Errors["Id"][0].ShouldContain("Not found.");

        // Verify entity is correctly filtered out of standard queries
        var hiddenComp = await FindEntityAsync<BenefitComponent>(validCompId);
        hiddenComp.ShouldBeNull();

        // Verify soft-delete timestamp has been set on the database row
        var softDeleted = await FindEntityAsync<BenefitComponent>(validCompId, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }
}