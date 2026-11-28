using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.Components.Earnings;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Earnings;

public class BatchDeleteEarningComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchDeleteEarningComponent_MixedValidAndInvalid_ReturnsPartialSuccess()
    {
        var validCompId = Guid.Empty;
        var systemCompId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var validComp = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId,
                DisplayName = $"Batch_Del_{Guid.NewGuid():N}",
                EarningType = EarningType.Custom,
                Status = ComponentStatus.Active,
                IsUserConfigurable = true
            };

            var systemComp = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId,
                DisplayName = $"System_Comp_{Guid.NewGuid():N}",
                EarningType = EarningType.Basic,
                Status = ComponentStatus.Active,
                IsUserConfigurable = false // Should prevent deletion
            };

            await db.EarningComponents.AddRangeAsync(validComp, systemComp);
            await db.SaveChangesAsync();

            validCompId = validComp.Id;
            systemCompId = systemComp.Id;
        });

        var fakeId = Guid.NewGuid();

        var req = new BatchDeleteEarningComponentRequest
        {
            Items =
            [
                new() { Id = validCompId, IfMatch = await GetConcurrencyTokenAsync<EarningComponent>(validCompId) },
                new() { Id = systemCompId, IfMatch = await GetConcurrencyTokenAsync<EarningComponent>(systemCompId) },
                new() { Id = fakeId, IfMatch = "0" }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeleteEarningComponentEndpoint, BatchDeleteEarningComponentRequest,
                    BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(3);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(2);

        res.Successful.Any(s => s.Id == validCompId).ShouldBeTrue();

        var systemFailure = res.Failed.First(f => f.Index == 1);
        systemFailure.Status.ShouldBe(409);
        systemFailure.Errors["Id"][0].ShouldContain("System-configured components cannot be deleted");

        var notFoundFailure = res.Failed.First(f => f.Index == 2);
        notFoundFailure.Status.ShouldBe(404);
        notFoundFailure.Errors["Id"][0].ShouldContain("Not found.");

        // Verify entity is correctly filtered out of standard queries
        var hiddenComp = await FindEntityAsync<EarningComponent>(validCompId);
        hiddenComp.ShouldBeNull();

        // Verify soft-delete timestamp has been set on the database row
        var softDeleted = await FindEntityAsync<EarningComponent>(validCompId, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();

        // Verify system component is untouched
        var systemCompDb = await FindEntityAsync<EarningComponent>(systemCompId);
        systemCompDb.ShouldNotBeNull();
        systemCompDb.DeletedAt.ShouldBeNull();
    }
}