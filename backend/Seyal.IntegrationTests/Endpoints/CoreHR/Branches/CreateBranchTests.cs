using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Branches;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Branches;

public class CreateBranchTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateBranch_WithIsHq_DemotesExistingHQ()
    {
        var request = new CreateBranchRequest
        {
            Name = "New HQ",
            Code = "NEW-HQ",
            IsHq = true
        };

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var (rsp, res) =
            await client.POSTAsync<CreateBranchEndpoint, CreateBranchRequest, BranchResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);

        var verifiedOldHq =
            await ExecuteDbContextAsync(async db
                => await db.Branches.AsNoTracking().FirstAsync(b => b.Id == DefaultBranchId));
        var verifiedNewHq =
            await ExecuteDbContextAsync(async db => await db.Branches.AsNoTracking().FirstAsync(b => b.Id == res.Id));

        verifiedOldHq.IsHq.ShouldBeFalse();
        verifiedNewHq.IsHq.ShouldBeTrue();
    }

    [Fact]
    public async Task CreateBranch_DuplicateCode_ReturnsConflict()
    {
        var code = $"DUP-{Guid.NewGuid():N}"[..10];

        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(new() { OrganizationId = DefaultOrganizationId, Name = "Existing", Code = code });
            await db.SaveChangesAsync();
        });

        var request = new CreateBranchRequest
        {
            Name = "Duplicate Branch",
            Code = code
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<CreateBranchEndpoint, CreateBranchRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("A branch with this code already exists in your organization");
    }

    [Fact]
    public async Task CreateBranch_CodeMatchesSoftDeleted_ReturnsConflictWithMessage()
    {
        var code = $"DEL-{Guid.NewGuid():N}"[..10];

        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, Name = "Deleted", Code = code, DeletedAt = DateTime.UtcNow
                });
            await db.SaveChangesAsync();
        });

        var request = new CreateBranchRequest
        {
            Name = "New Branch Attempt",
            Code = code
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<CreateBranchEndpoint, CreateBranchRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("This code belongs to a deleted branch. Please restore it or use a different code.");
    }

    [Fact]
    public async Task CreateBranch_WithValidWorkWeekProfile_Succeeds()
    {
        var profileId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var profile = new WorkWeekProfile
                { OrganizationId = DefaultOrganizationId, Name = $"ValidWwp_{Guid.NewGuid():N}" };
            db.WorkWeekProfiles.Add(profile);
            await db.SaveChangesAsync();
            profileId = profile.Id;
        });

        var request = new CreateBranchRequest
        {
            Name = "Profile Bound Branch",
            Code = $"PBB-{Guid.NewGuid():N}"[..10],
            WorkWeekProfileId = profileId
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.POSTAsync<CreateBranchEndpoint, CreateBranchRequest, BranchResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();

        var branch = await ExecuteDbContextAsync(async db =>
                         await db.Branches.AsNoTracking().FirstAsync(b => b.Id == res.Id));
        branch.WorkWeekProfileId.ShouldBe(profileId);
    }

    [Fact]
    public async Task CreateBranch_WithUnknownWorkWeekProfile_ReturnsBadRequest()
    {
        var request = new CreateBranchRequest
        {
            Name = "Invalid Profile Branch",
            Code = $"HCK-{Guid.NewGuid():N}"[..10],
            WorkWeekProfileId = Guid.NewGuid()
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<CreateBranchEndpoint, CreateBranchRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Invalid Work Week Profile selected.");
    }

    [Fact]
    public async Task CreateBranch_WithoutPattern_DefaultsToBranchCodeSeq4()
    {
        var request = new CreateBranchRequest
        {
            Name = "Default Pattern Branch",
            Code = $"DEF-{Guid.NewGuid():N}"[..10]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.POSTAsync<CreateBranchEndpoint, CreateBranchRequest, BranchResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();

        var branch = await ExecuteDbContextAsync(async db =>
                         await db.Branches.AsNoTracking().FirstAsync(b => b.Id == res.Id));
        branch.EmployeeCodePattern.ShouldBe("{BRANCH_CODE}-{SEQ:4}");
    }

    [Fact]
    public async Task CreateBranch_WithValidCustomPattern_PersistsCustom()
    {
        var customPattern = "EMP-{YYYY}-{BRANCH_CODE}-{SEQ:6}";
        var request = new CreateBranchRequest
        {
            Name = "Custom Pattern Branch",
            Code = $"CUS-{Guid.NewGuid():N}"[..10],
            EmployeeCodePattern = customPattern
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.POSTAsync<CreateBranchEndpoint, CreateBranchRequest, BranchResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();

        var branch = await ExecuteDbContextAsync(async db =>
                         await db.Branches.AsNoTracking().FirstAsync(b => b.Id == res.Id));
        branch.EmployeeCodePattern.ShouldBe(customPattern);
    }

    [Fact]
    public async Task CreateBranch_WithInvalidPattern_ReturnsBadRequest()
    {
        var request = new CreateBranchRequest
        {
            Name = "Invalid Pattern Branch",
            Code = $"INV-{Guid.NewGuid():N}"[..10],
            EmployeeCodePattern = "{BRANCH_CODE}-{YYYY}" // Missing {SEQ}
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<CreateBranchEndpoint, CreateBranchRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Pattern must include a sequence token like {SEQ} or {SEQ:4}.");
    }
}

public class CreateFirstBranchTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    protected override bool SeedDefaultBranchAndEmployee => false;

    [Fact]
    public async Task CreateBranch_FirstBranch_ForcesIsHq()
    {
        var request = new CreateBranchRequest
        {
            Name = "First Branch",
            Code = "BR-FIRST",
            IsHq = false
        };

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", "none");
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
        });

        var (rsp, res) =
            await client.POSTAsync<CreateBranchEndpoint, CreateBranchRequest, BranchResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        var (detailHttp, detail) =
            await client.GETAsync<GetBranchEndpoint, GetBranchRequest, BranchResponse>(new() { Id = res.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonSerializer.Serialize(res).ShouldBe(JsonSerializer.Serialize(detail));

        res.IsHq.ShouldBeTrue();
        res.EmployeeCodePattern.ShouldBe("{BRANCH_CODE}-{SEQ:4}");

        var createdBranch =
            await ExecuteDbContextAsync(async db => await db.Branches.AsNoTracking().FirstAsync(b => b.Id == res.Id));
        createdBranch.IsHq.ShouldBeTrue();
    }
}