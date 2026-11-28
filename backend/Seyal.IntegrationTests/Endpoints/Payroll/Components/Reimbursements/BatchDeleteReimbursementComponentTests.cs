using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.Payroll.Components.Reimbursements;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.Components.Reimbursements;

public class BatchDeleteReimbursementComponentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchDeleteReimbursementComponent_MixedValidAndInvalid_ReturnsPartialSuccess()
    {
        var validCompId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var validComp = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId,
                DisplayName = $"Batch_Del_Reimb_{Guid.NewGuid():N}",
                ReimbursementType = ReimbursementType.Custom,
                Status = ComponentStatus.Active
            };

            db.ReimbursementComponents.Add(validComp);
            await db.SaveChangesAsync();

            validCompId = validComp.Id;
        });

        var fakeId = Guid.NewGuid();

        var req = new BatchDeleteReimbursementComponentRequest
        {
            Items =
            [
                new()
                {
                    Id = validCompId, IfMatch = await GetConcurrencyTokenAsync<ReimbursementComponent>(validCompId)
                },
                new() { Id = fakeId, IfMatch = "0" }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchDeleteReimbursementComponentEndpoint, BatchDeleteReimbursementComponentRequest,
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
        var hiddenComp = await FindEntityAsync<ReimbursementComponent>(validCompId);
        hiddenComp.ShouldBeNull();

        // Verify soft-delete timestamp has been set on the database row
        var softDeleted = await FindEntityAsync<ReimbursementComponent>(validCompId, true);
        softDeleted.ShouldNotBeNull();
        softDeleted.DeletedAt.ShouldNotBeNull();
    }
}