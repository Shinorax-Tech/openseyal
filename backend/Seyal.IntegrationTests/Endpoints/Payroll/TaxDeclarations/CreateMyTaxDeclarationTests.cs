using System.Net;
using FastEndpoints;
using Seyal.Domain.Common;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.TaxDeclarations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.TaxDeclarations;

public class CreateMyTaxDeclarationTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData("2024-2025"), InlineData("2024-25"), InlineData("FY24-25")]
    public async Task Create_ValidPayload_ReturnsCreatedAndDefaultsToSubmitted(string fiscalYear)
    {
        var req = new CreateMyTaxDeclarationRequest
        {
            FiscalYear = fiscalYear,
            TaxRegime = TaxRegime.India_Old_2026,
            Items =
            [
                new()
                {
                    InvestmentType = InvestmentType.Ppf,
                    DeclaredAmount = 50000m,
                    AdditionalDetails = new()
                    {
                        ["BankOrPostOffice"] = "State Bank of India",
                        ["AccountNumber"] = "123456789012"
                    }
                }
            ]
        };

        var client = CreateIdempotentClient();
        var (rsp, res) =
            await client
                .POSTAsync<CreateMyTaxDeclarationEndpoint, CreateMyTaxDeclarationRequest, TaxDeclarationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.FiscalYear.ShouldBe("2024-2025");
        res.Status.ShouldBe(InvestmentDeclarationStatus.Submitted);
        res.Items.Count.ShouldBe(1);
        res.Items.Single().SectionCategory.ShouldBe(SectionCategory.Section80C);
        res.Items.First().ApprovedAmount.ShouldBe(0m); // Should be strictly zero on creation
    }

    [Fact]
    public async Task Create_DuplicateFiscalYear_ReturnsConflict()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.InvestmentDeclarations.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    FiscalPeriod = FiscalPeriod.ParseIndianFiscalYear("2024-2025"),
                    Status = InvestmentDeclarationStatus.Submitted
                });
            await db.SaveChangesAsync();
        });

        var req = new CreateMyTaxDeclarationRequest { FiscalYear = "2024-2025", TaxRegime = TaxRegime.India_New_2026 };

        var client = CreateIdempotentClient();
        var (rsp, _) =
            await client.POSTAsync<CreateMyTaxDeclarationEndpoint, CreateMyTaxDeclarationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Create_WithInvalidProofFile_ReturnsBadRequest()
    {
        var foreignFileId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            // Generate dynamic auxiliary user
            var otherUserId = Guid.NewGuid();
            var otherEmployeeId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = otherUserId, ClerkId = Guid.NewGuid().ToString(), Email = $"other_{Guid.NewGuid():N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            db.Employees.Add(
                new() { Id = otherEmployeeId, UserId = otherUserId, OrganizationId = DefaultOrganizationId });

            // Assign file to the auxiliary user
            db.Files.Add(
                new()
                {
                    Id = foreignFileId, OrganizationId = DefaultOrganizationId, EmployeeId = otherEmployeeId,
                    UploadedById = otherEmployeeId, Name = "Receipt.pdf",
                    Purpose = FilePurpose.TaxProof
                });

            await db.SaveChangesAsync();
        });

        var req = new CreateMyTaxDeclarationRequest
        {
            FiscalYear = "2025-2026",
            TaxRegime = TaxRegime.India_Old_2026,
            Items =
            [
                new()
                {
                    InvestmentType = InvestmentType.Ppf,
                    DeclaredAmount = 50000m,
                    ProofFileId = foreignFileId,
                    AdditionalDetails = new()
                    {
                        ["BankOrPostOffice"] = "State Bank of India",
                        ["AccountNumber"] = "123456789012"
                    }
                }
            ]
        };

        var client = CreateIdempotentClient();
        var (rsp, _) =
            await client.POSTAsync<CreateMyTaxDeclarationEndpoint, CreateMyTaxDeclarationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("do not belong to you");
    }

    [Fact]
    public async Task Create_WithWrongFilePurpose_ReturnsBadRequest()
    {
        var wrongPurposeFileId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            db.Files.Add(
                new()
                {
                    Id = wrongPurposeFileId, OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    UploadedById = DefaultEmployeeId, Name = "Receipt.pdf",
                    Purpose = FilePurpose.ReimbursementProof // Incorrect purpose
                });

            await db.SaveChangesAsync();
        });

        var req = new CreateMyTaxDeclarationRequest
        {
            FiscalYear = "2025-2026",
            TaxRegime = TaxRegime.India_Old_2026,
            Items =
            [
                new()
                {
                    InvestmentType = InvestmentType.Ppf,
                    DeclaredAmount = 50000m,
                    ProofFileId = wrongPurposeFileId,
                    AdditionalDetails = new()
                    {
                        ["BankOrPostOffice"] = "State Bank of India",
                        ["AccountNumber"] = "123456789012"
                    }
                }
            ]
        };

        var client = CreateIdempotentClient();
        var (rsp, _) =
            await client.POSTAsync<CreateMyTaxDeclarationEndpoint, CreateMyTaxDeclarationRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("incorrect file purpose");
    }
}