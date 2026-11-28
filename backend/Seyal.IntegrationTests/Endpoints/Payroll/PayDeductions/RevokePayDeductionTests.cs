using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.Common;
using Seyal.Features.Payroll.PayDeductions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.PayDeductions;

public class RevokePayDeductionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task RevokePayDeduction_ValidRequest_Succeeds()
    {
        var deductionId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var deduction = new PayDeduction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(40)),
                Days = 1.0m,
                Reason = "Valid Revocation Test"
            };
            db.PayDeductions.Add(deduction);
            await db.SaveChangesAsync();

            deductionId = deduction.Id;
            token = ConcurrencyTokenHelper.ToHeader(deduction.xmin);
        });

        var req = new RevokePayDeductionRequest
        {
            Id = deductionId,
            IfMatch = token,
            RevocationReason = "Medical certificate provided"
        };

        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.POSTAsync<RevokePayDeductionEndpoint, RevokePayDeductionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);

        var revokedDeduction = await FindEntityAsync<PayDeduction>(deductionId);
        revokedDeduction.ShouldNotBeNull();
        revokedDeduction.IsRevoked.ShouldBeTrue();
        revokedDeduction.RevokedAt.ShouldNotBeNull();
        revokedDeduction.RevokedById.ShouldBe(DefaultEmployeeId);
        revokedDeduction.RevocationReason.ShouldBe("Medical certificate provided");
    }

    [Fact]
    public async Task RevokePayDeduction_AlreadyRevoked_ReturnsBadRequest()
    {
        var deductionId = Guid.Empty;
        var token = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var deduction = new PayDeduction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(41)),
                Days = 0.5m,
                Reason = "Already Revoked Test",
                IsRevoked = true,
                RevocationReason = "Already did this",
                RevokedAt = DateTime.UtcNow
            };
            db.PayDeductions.Add(deduction);
            await db.SaveChangesAsync();

            deductionId = deduction.Id;
            token = ConcurrencyTokenHelper.ToHeader(deduction.xmin);
        });

        var req = new RevokePayDeductionRequest
        {
            Id = deductionId,
            IfMatch = token,
            RevocationReason = "Trying again"
        };

        var client = CreateIdempotentClient(token);

        var (rsp, _) =
            await client.POSTAsync<RevokePayDeductionEndpoint, RevokePayDeductionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("already been revoked");
    }

    [Fact]
    public async Task RevokePayDeduction_ConcurrencyMismatch_ReturnsPreconditionFailed()
    {
        var deductionId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var deduction = new PayDeduction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(42)),
                Days = 1.0m,
                Reason = "Concurrency Test"
            };
            db.PayDeductions.Add(deduction);
            await db.SaveChangesAsync();
            deductionId = deduction.Id;
        });

        var fakeToken = ConcurrencyTokenHelper.ToHeader(999999);

        var req = new RevokePayDeductionRequest
        {
            Id = deductionId,
            IfMatch = fakeToken,
            RevocationReason = "Should fail"
        };

        var client = CreateIdempotentClient(fakeToken);

        var (rsp, _) =
            await client.POSTAsync<RevokePayDeductionEndpoint, RevokePayDeductionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}