using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Branches;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Branches;

public class UpdateBranchTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateBranch_ValidRequest_Succeeds()
    {
        var branchId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
                { OrganizationId = DefaultOrganizationId, Name = "To Update", Code = $"UPD-{Guid.NewGuid():N}"[..10] };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();

            var freshBranch = await db.Branches.AsNoTracking().FirstAsync(b => b.Id == branch.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshBranch.xmin);
            branchId = branch.Id;
        });

        var request = new UpdateBranchRequest
        {
            Id = branchId,
            Name = "Updated Branch Name",
            Code = "NEW-CODE",
            Timezone = "UTC",
            Currency = CurrencyCode.USD
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) = await client.PATCHAsync<UpdateBranchEndpoint, UpdateBranchRequest, BranchResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.Name.ShouldBe("Updated Branch Name");
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.Trim('"').ShouldBe(res.ConcurrencyToken);

        var updated =
            await ExecuteDbContextAsync(async db => await db.Branches.AsNoTracking().FirstAsync(b => b.Id == branchId));
        updated.Name.ShouldBe("Updated Branch Name");
        updated.Code.ShouldBe("NEW-CODE");
        updated.Timezone.ShouldBe("UTC");
    }

    [Fact]
    public async Task UpdateBranch_PromoteToHQ_DemotesExisting()
    {
        var branchStandardId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branchStandard = new Branch
                { OrganizationId = DefaultOrganizationId, Name = "Standard", Code = "STD-1", IsHq = false };

            db.Branches.Add(branchStandard);
            await db.SaveChangesAsync();

            var freshStandard = await db.Branches.AsNoTracking().FirstAsync(b => b.Id == branchStandard.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshStandard.xmin);

            branchStandardId = branchStandard.Id;
        });

        var request = new UpdateBranchRequest
        {
            Id = branchStandardId,
            Name = "Standard",
            Code = "STD-1",
            IsHq = true
        };

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", ifMatch);
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var (rsp, res) = await client.PATCHAsync<UpdateBranchEndpoint, UpdateBranchRequest, BranchResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.IsHq.ShouldBeTrue();
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        var verifiedOldHq =
            await ExecuteDbContextAsync(async db
                => await db.Branches.AsNoTracking().FirstAsync(b => b.Id == DefaultBranchId));
        var verifiedNewHq =
            await ExecuteDbContextAsync(async db
                => await db.Branches.AsNoTracking().FirstAsync(b => b.Id == branchStandardId));

        verifiedOldHq.IsHq.ShouldBeFalse();
        verifiedNewHq.IsHq.ShouldBeTrue();
    }

    [Fact]
    public async Task UpdateBranch_DemoteOnlyHQ_ReturnsConflict()
    {
        var ifMatch = await GetConcurrencyTokenAsync<Branch>(DefaultBranchId);

        var request = new UpdateBranchRequest
        {
            Id = DefaultBranchId,
            Name = "Default HQ Branch",
            Code = "HQ",
            IsHq = false
        };

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.TryAddWithoutValidation("If-Match", ifMatch);
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var (rsp, _) = await client.PATCHAsync<UpdateBranchEndpoint, UpdateBranchRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("The only branch must remain HQ.");
    }

    [Fact]
    public async Task UpdateBranch_ConcurrencyMismatch_ReturnsPreconditionFailed()
    {
        var branchId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId, Name = "Concurrency", Code = $"CON-{Guid.NewGuid():N}"[..10]
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
            branchId = branch.Id;
        });

        var invalidIfMatch = ConcurrencyTokenHelper.ToHeader(999999);

        var request = new UpdateBranchRequest
        {
            Id = branchId,
            Name = "Attempt Edit",
            Code = "NEWCODE"
        };

        var client = CreateIdempotentClient(invalidIfMatch);

        var (rsp, _) = await client.PATCHAsync<UpdateBranchEndpoint, UpdateBranchRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }

    [Fact]
    public async Task UpdateBranch_CodeMatchesSoftDeleted_ReturnsConflictWithMessage()
    {
        var activeBranchId = Guid.Empty;
        var ifMatch = string.Empty;
        var deletedCode = $"DEL-{Guid.NewGuid():N}"[..10];

        await ExecuteDbContextAsync(async db =>
        {
            var deletedBranch = new Branch
            {
                OrganizationId = DefaultOrganizationId, Name = "Deleted", Code = deletedCode,
                DeletedAt = DateTime.UtcNow
            };
            var activeBranch = new Branch
                { OrganizationId = DefaultOrganizationId, Name = "Active", Code = $"ACT-{Guid.NewGuid():N}"[..10] };

            await db.Branches.AddRangeAsync(deletedBranch, activeBranch);
            await db.SaveChangesAsync();

            var freshActive = await db.Branches.AsNoTracking().FirstAsync(b => b.Id == activeBranch.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshActive.xmin);
            activeBranchId = activeBranch.Id;
        });

        var request = new UpdateBranchRequest
        {
            Id = activeBranchId,
            Name = "Updated Name",
            Code = deletedCode
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) = await client.PATCHAsync<UpdateBranchEndpoint, UpdateBranchRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("This code belongs to a deleted branch. Please restore it or use a different code.");
    }

    [Fact]
    public async Task UpdateBranch_AssignWorkWeekProfile_Succeeds()
    {
        var profileId = Guid.Empty;
        var branchId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var profile = new WorkWeekProfile
                { OrganizationId = DefaultOrganizationId, Name = $"UpdateBranchProfile_{Guid.NewGuid():N}" };
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId, Name = "Standard Branch", Code = $"SBC-{Guid.NewGuid():N}"[..10]
            };
            db.WorkWeekProfiles.Add(profile);
            db.Branches.Add(branch);
            await db.SaveChangesAsync();

            var freshBranch = await db.Branches.AsNoTracking().FirstAsync(b => b.Id == branch.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshBranch.xmin);

            profileId = profile.Id;
            branchId = branch.Id;
        });

        var request = new UpdateBranchRequest
        {
            Id = branchId,
            IfMatch = ifMatch,
            Name = "Standard Branch",
            Code = "PREV-CODE",
            WorkWeekProfileId = profileId
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) = await client.PATCHAsync<UpdateBranchEndpoint, UpdateBranchRequest, BranchResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        var updated =
            await ExecuteDbContextAsync(async db => await db.Branches.AsNoTracking().FirstAsync(b => b.Id == branchId));
        updated.WorkWeekProfileId.ShouldBe(profileId);
    }

    [Fact]
    public async Task UpdateBranch_WithValidPattern_Succeeds()
    {
        var branchId = Guid.Empty;
        var ifMatch = string.Empty;
        var newPattern = "{BRANCH_CODE}-{YY}-{SEQ:5}";

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId,
                Name = "Pattern Branch",
                Code = $"PB-{Guid.NewGuid():N}"[..10],
                EmployeeCodePattern = "{BRANCH_CODE}-{SEQ:4}"
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();

            var freshBranch = await db.Branches.AsNoTracking().FirstAsync(b => b.Id == branch.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshBranch.xmin);
            branchId = branch.Id;
        });

        var request = new UpdateBranchRequest
        {
            Id = branchId,
            Name = "Pattern Branch",
            Code = "PB-CODE",
            EmployeeCodePattern = newPattern
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, res) = await client.PATCHAsync<UpdateBranchEndpoint, UpdateBranchRequest, BranchResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.EmployeeCodePattern.ShouldBe(newPattern);

        var updated = await ExecuteDbContextAsync(async db =>
                          await db.Branches.AsNoTracking().FirstAsync(b => b.Id == branchId));
        updated.EmployeeCodePattern.ShouldBe(newPattern);
    }

    [Fact]
    public async Task UpdateBranch_WithInvalidPattern_ReturnsBadRequest()
    {
        var branchId = Guid.Empty;
        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var branch = new Branch
            {
                OrganizationId = DefaultOrganizationId,
                Name = "Invalid Pattern Branch",
                Code = $"IPB-{Guid.NewGuid():N}"[..10]
            };
            db.Branches.Add(branch);
            await db.SaveChangesAsync();

            var freshBranch = await db.Branches.AsNoTracking().FirstAsync(b => b.Id == branch.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshBranch.xmin);
            branchId = branch.Id;
        });

        var request = new UpdateBranchRequest
        {
            Id = branchId,
            Name = "Invalid Pattern Branch",
            Code = "IPB-CODE",
            EmployeeCodePattern = "{BRANCH_CODE}-{YYYY}" // Missing SEQ
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) = await client.PATCHAsync<UpdateBranchEndpoint, UpdateBranchRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Pattern must include a sequence token like {SEQ} or {SEQ:4}.");
    }
}