using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Seyal.Domain.Entities;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.BankDetails;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.BankDetails;

public class UpdateEmployeeBankDetailTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateEmployeeBankDetail_NewRecord_CreatesSuccessfully()
    {
        using var scope = App.Services.CreateScope();

        var request = new UpsertBankDetailRequest
        {
            Id = DefaultEmployeeId,
            BankName = "Test Bank",
            AccountNumber = "1234567890",
            BankRoutingCode = "ABCD0123456",
            NationalTaxId = "ABCDE1234F"
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.PUTAsync<UpdateEmployeeBankDetailEndpoint, UpsertBankDetailRequest, BankDetailDto>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.BankName.ShouldBe("Test Bank");
        res.AccountNumber.ShouldBe("1234567890");

        var dbRecord = await ExecuteDbContextAsync(async checkDb =>
                           await checkDb.BankDetails.AsNoTracking()
                                        .FirstOrDefaultAsync(b
                                            => b.EmployeeId == DefaultEmployeeId && b.EffectiveTo == null));

        dbRecord.ShouldNotBeNull();
        dbRecord.NationalTaxId.ShouldBe("ABCDE1234F");
        dbRecord.EffectiveFrom.ShouldBe(DateOnly.FromDateTime(DateTime.UtcNow));

        var auditLog = await ExecuteDbContextAsync(async checkDb =>
                           await checkDb.AuditLogs.AsNoTracking()
                                        .OrderByDescending(a => a.CreatedAt)
                                        .FirstAsync(a => a.EntityId == dbRecord.Id.ToString()));
        var auditChanges = auditLog.Changes ?? string.Empty;
        auditChanges.ShouldContain("[REDACTED]");
        auditChanges.ShouldNotContain(request.AccountNumber);
        auditChanges.ShouldNotContain(request.BankRoutingCode);
        auditChanges.ShouldNotContain(request.NationalTaxId);
    }

    [Fact]
    public async Task UpdateEmployeeBankDetail_ExistingRecord_UpdatesSuccessfully()
    {
        using var scope = App.Services.CreateScope();

        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async writeDb =>
        {
            var bankDetail = new BankDetail
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                BankName = "Old Bank",
                AccountNumber = "00000",
                BankRoutingCode = "WXYZ0000000",
                NationalTaxId = "ZZZZZ9999Z",
                EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-1))
            };
            writeDb.BankDetails.Add(bankDetail);
            await writeDb.SaveChangesAsync();

            var freshDetail = await writeDb.BankDetails.AsNoTracking().FirstAsync(b => b.Id == bankDetail.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshDetail.xmin);
        });

        var request = new UpsertBankDetailRequest
        {
            Id = DefaultEmployeeId,
            BankName = "New Bank",
            AccountNumber = "9876543210",
            BankRoutingCode = "ABCD0123456",
            NationalTaxId = "ABCDE1234F"
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) =
            await client.PUTAsync<UpdateEmployeeBankDetailEndpoint, UpsertBankDetailRequest, BankDetailDto>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.BankName.ShouldBe("New Bank");

        // Verify temporal creation logic
        var dbRecords = await ExecuteDbContextAsync(async checkDb =>
                            await checkDb.BankDetails.AsNoTracking().Where(b => b.EmployeeId == DefaultEmployeeId)
                                         .ToListAsync());

        dbRecords.Count.ShouldBe(2);

        var oldRecord = dbRecords.Single(b => b.EffectiveTo != null);
        oldRecord.BankName.ShouldBe("Old Bank");
        oldRecord.EffectiveTo.ShouldBe(DateOnly.FromDateTime(DateTime.UtcNow));

        var newRecord = dbRecords.Single(b => b.EffectiveTo == null);
        newRecord.BankName.ShouldBe("New Bank");
        newRecord.AccountNumber.ShouldBe("9876543210");
        newRecord.EffectiveFrom.ShouldBe(DateOnly.FromDateTime(DateTime.UtcNow));
    }

    [Fact]
    public async Task UpdateEmployeeBankDetail_InvalidInput_ReturnsBadRequest()
    {
        var request = new UpsertBankDetailRequest
        {
            Id = DefaultEmployeeId,
            BankName = "",                // Fails NotEmpty
            AccountNumber = new('A', 51), // Fails MaxLength(50)
            BankRoutingCode = "",         // Fails NotEmpty
            NationalTaxId = ""            // Fails NotEmpty
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.PUTAsync<UpdateEmployeeBankDetailEndpoint, UpsertBankDetailRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Bank name is required.");
        content.ShouldContain("must be 50 characters or fewer.");
        content.ShouldContain("Routing code is required.");
        content.ShouldContain("National Tax ID is required.");
    }

    [Fact]
    public async Task UpdateEmployeeBankDetail_InvalidIfMatch_ReturnsPreconditionFailed()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var bankDetail = new BankDetail
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                BankName = "Old Bank",
                AccountNumber = "00000",
                BankRoutingCode = "WXYZ0000000",
                NationalTaxId = "ZZZZZ9999Z",
                EffectiveFrom = DateOnly.FromDateTime(DateTime.UtcNow.AddMonths(-1))
            };
            db.BankDetails.Add(bankDetail);
            await db.SaveChangesAsync();
        });

        var request = new UpsertBankDetailRequest
        {
            Id = DefaultEmployeeId,
            BankName = "New Bank",
            AccountNumber = "11111",
            BankRoutingCode = "ABCD0123456",
            NationalTaxId = "ABCDE1234F"
        };

        var client = CreateIdempotentClient("\"999999\""); // Invalid Token resulting in DbUpdateConcurrencyException

        var (rsp, _) =
            await client.PUTAsync<UpdateEmployeeBankDetailEndpoint, UpsertBankDetailRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task UpdateEmployeeBankDetail_WithoutPermission_ReturnsForbidden()
    {
        var request = new UpsertBankDetailRequest
        {
            Id = DefaultEmployeeId,
            BankName = "Test Bank",
            AccountNumber = "1234567890",
            BankRoutingCode = "ABCD0123456",
            NationalTaxId = "ABCDE1234F"
        };

        var client = CreateIdempotentClient();
        client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); // Drop permissions

        var (rsp, _) =
            await client.PUTAsync<UpdateEmployeeBankDetailEndpoint, UpsertBankDetailRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}