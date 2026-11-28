using System.Net;
using FastEndpoints;
using Seyal.Features.CoreHR.BankDetails;
using Seyal.Features.Identity.Profile;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Identity.Profile;

public class UpdateMeBankDetailTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateMeBankDetail_CreatesAndUpdatesOwnRecord()
    {
        var client = CreateIdempotentClient();

        var createRequest = new UpsertBankDetailRequest
        {
            BankName = "My Bank",
            AccountNumber = "1112223334",
            BankRoutingCode = "MYBK0123456",
            NationalTaxId = "MYPAN1234Z"
        };

        // Create Profile (Should return 201)
        var (rspCreate, resCreate) =
            await client.PUTAsync<UpdateMeBankDetailEndpoint, UpsertBankDetailRequest, BankDetailDto>(createRequest);

        rspCreate.StatusCode.ShouldBe(HttpStatusCode.Created);
        resCreate.ShouldNotBeNull();
        resCreate.BankName.ShouldBe("My Bank");

        // Update Profile (Should return 200)
        var updateRequest = new UpsertBankDetailRequest
        {
            IfMatch = resCreate.ConcurrencyToken,
            BankName = "My Updated Bank",
            AccountNumber = "9998887776",
            BankRoutingCode = "MYBK0123456",
            NationalTaxId = "MYPAN1234Z"
        };

        var updateClient = CreateIdempotentClient(resCreate.ConcurrencyToken);

        var (rspUpdate, resUpdate) =
            await updateClient.PUTAsync<UpdateMeBankDetailEndpoint, UpsertBankDetailRequest, BankDetailDto>(
                updateRequest);

        rspUpdate.StatusCode.ShouldBe(HttpStatusCode.OK);
        resUpdate.ShouldNotBeNull();
        resUpdate.BankName.ShouldBe("My Updated Bank");
        resUpdate.AccountNumber.ShouldBe("9998887776");
    }

    [Fact]
    public async Task UpdateMeBankDetail_WithoutOrganizationContext_ReturnsForbidden()
    {
        var request = new UpsertBankDetailRequest
        {
            BankName = "Lone Bank",
            AccountNumber = "12345",
            BankRoutingCode = "ABCD0123456",
            NationalTaxId = "ABCDE1234F"
        };

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", Guid.NewGuid().ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", "none");
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var (rsp, _) =
            await client.PUTAsync<UpdateMeBankDetailEndpoint, UpsertBankDetailRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}