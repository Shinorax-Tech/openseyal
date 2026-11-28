using System.Net;
using System.Text.Json;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.CoreHR.Departments;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Departments;

public class CreateDepartmentTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateDepartment_ValidRequest_Succeeds()
    {
        var request = new CreateDepartmentRequest
        {
            Name = "Product Management",
            BranchId = DefaultBranchId
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<CreateDepartmentEndpoint, CreateDepartmentRequest, DepartmentResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        var (detailHttp, detail) =
            await client.GETAsync<GetDepartmentEndpoint, GetDepartmentRequest, DepartmentResponse>(
                new() { Id = res.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonSerializer.Serialize(res).ShouldBe(JsonSerializer.Serialize(detail));

        res.Name.ShouldBe(request.Name);
        res.BranchId.ShouldBe(request.BranchId);
        res.BranchName.ShouldNotBeNullOrWhiteSpace();

        using var createdJson = JsonDocument.Parse(await rsp.Content.ReadAsStringAsync());
        createdJson.RootElement.GetProperty("id").GetGuid().ShouldBe(res.Id);
        createdJson.RootElement.TryGetProperty("departmentId", out _).ShouldBeFalse();
        rsp.Headers.ETag.ShouldNotBeNull();
        rsp.Headers.ETag.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        rsp.Headers.Location.ToString().ShouldEndWith($"/departments/{res.Id}");

        var (getRsp, fetched) = await CreateClient()
                                    .GETAsync<GetDepartmentEndpoint, GetDepartmentRequest, DepartmentResponse>(
                                        new() { Id = res.Id });
        getRsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        fetched.Id.ShouldBe(res.Id);

        var (replayRsp, replay) = await client
                                      .POSTAsync<CreateDepartmentEndpoint, CreateDepartmentRequest,
                                          DepartmentResponse>(request);
        replayRsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        replay.Id.ShouldBe(res.Id);
        replay.ConcurrencyToken.ShouldBe(res.ConcurrencyToken);
        JsonSerializer.Serialize(replay).ShouldBe(JsonSerializer.Serialize(res));

        var dept = await FindEntityAsync<Department>(res.Id);
        dept.ShouldNotBeNull();
        dept.Name.ShouldBe("Product Management");
        dept.BranchId.ShouldBe(DefaultBranchId);
    }

    [Fact]
    public async Task CreateDepartment_DuplicateName_ReturnsConflict()
    {
        var existingName = "Marketing";

        await ExecuteDbContextAsync(async db =>
        {
            db.Departments.Add(
                new() { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = existingName });
            await db.SaveChangesAsync();
        });

        var request = new CreateDepartmentRequest
        {
            Name = existingName,
            BranchId = DefaultBranchId
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.POSTAsync<CreateDepartmentEndpoint, CreateDepartmentRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("A department with this name already exists in this branch.");
    }

    [Fact]
    public async Task CreateDepartment_SameNameDifferentBranch_Succeeds()
    {
        var name = "HR";
        var otherBranchId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(
                new() { Id = otherBranchId, OrganizationId = DefaultOrganizationId, Name = "Branch 2", Code = "B2" });
            db.Departments.Add(
                new() { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = name });
            await db.SaveChangesAsync();
        });

        var request = new CreateDepartmentRequest
        {
            Name = name,
            BranchId = otherBranchId
        };

        var client = CreateIdempotentClient();
        var (rsp, res) =
            await client
                .POSTAsync<CreateDepartmentEndpoint, CreateDepartmentRequest, DepartmentResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
    }
}