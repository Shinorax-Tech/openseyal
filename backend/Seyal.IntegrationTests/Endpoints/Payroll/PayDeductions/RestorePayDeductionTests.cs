using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.Payroll.PayDeductions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.PayDeductions;

public class RestorePayDeductionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RestorePayDeduction_ValidSoftDeleted_Succeeds()
    {
        var deductionId = Guid.Empty;
        var deductionToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var deduction = new PayDeduction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(70)),
                Days = 0.5m,
                Reason = "To be restored",
                DeletedAt = DateTime.UtcNow
            };
            db.PayDeductions.Add(deduction);
            await db.SaveChangesAsync();
            deductionId = deduction.Id;
            deductionToken = deduction.xmin.ToString();
        });

        var req = new RestorePayDeductionRequest { Id = deductionId };
        var client = CreateIdempotentClient(deductionToken);

        var (rsp, _) =
            await client.POSTAsync<RestorePayDeductionEndpoint, RestorePayDeductionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var restoredDeduction = await FindEntityAsync<PayDeduction>(deductionId);
        restoredDeduction.ShouldNotBeNull();
        restoredDeduction.DeletedAt.ShouldBeNull();
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task RestorePayDeduction_Exceeds1DayLimit_OnlyConflictsWhenUnrevoked(bool revoked)
    {
        var targetDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(71));
        var deletedDeductionId = Guid.Empty;
        var deletedDeductionToken = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var deletedDeduction = new PayDeduction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Date = targetDate,
                Days = 0.5m,
                Reason = "Old Deduction",
                IsRevoked = revoked,
                DeletedAt = DateTime.UtcNow
            };
            var activeDeduction = new PayDeduction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Date = targetDate,
                Days = 0.6m, // Restoring 0.5 would make it 1.1 -> conflict
                Reason = "New Deduction"
            };
            await db.PayDeductions.AddRangeAsync(deletedDeduction, activeDeduction);
            await db.SaveChangesAsync();
            deletedDeductionId = deletedDeduction.Id;
            deletedDeductionToken = deletedDeduction.xmin.ToString();
        });

        var req = new RestorePayDeductionRequest { Id = deletedDeductionId };
        var client = CreateIdempotentClient(deletedDeductionToken);

        var (rsp, _) =
            await client.POSTAsync<RestorePayDeductionEndpoint, RestorePayDeductionRequest, EmptyResponse>(req);

        if (revoked)
        {
            rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
            var restored = await FindEntityAsync<PayDeduction>(deletedDeductionId);
            restored.ShouldNotBeNull();
            restored.DeletedAt.ShouldBeNull();
            restored.IsRevoked.ShouldBeTrue();

            return;
        }

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("would exceed 1.0 day");
    }
}