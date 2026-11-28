using System.Net;
using FastEndpoints;
using Seyal.Features.CoreHR.Resignations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Resignations;

public class GetResignationTests(SeyalAppFixture app) : ResignationTestBase(app)
{
    [Fact]
    public async Task GetResignation_UnrelatedEmployee_ReturnsNotFound()
    {
        var request = await SubmitAsync();
        using var unrelated = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", Guid.NewGuid().ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", Guid.NewGuid().ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });
        var (hidden, _) =
            await unrelated.GETAsync<GetResignationEndpoint, ResignationIdRequest, EmptyResponse>(
                new() { Id = request.Id });
        hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}