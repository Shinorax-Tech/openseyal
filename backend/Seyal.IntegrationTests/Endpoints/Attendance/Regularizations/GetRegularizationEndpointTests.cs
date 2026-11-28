using System.Net;
using System.Text.Json;
using FastEndpoints;
using Seyal.Domain.Constants;
using Seyal.Features.Attendance.Regularizations;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Regularizations;

public class GetRegularizationEndpointTests(SeyalAppFixture app) : RegularizationTestBase(app)
{
    [Fact]
    public async Task DetailUsesScopedAuthority()
    {
        var request = await SubmitAsync();
        var (ok, body) = await CreateClient()
                             .GETAsync<GetRegularizationEndpoint, RegularizationIdRequest, RegularizationResponse>(
                                 new() { Id = request.Id });
        ok.StatusCode.ShouldBe(HttpStatusCode.OK);
        body.Id.ShouldBe(request.Id);
        ok.Headers.ETag.ShouldNotBeNull();
        var otherBranch = CreateClient(c =>
        {
            // Use another actor: the requester retains self access regardless of administrative branch grants.
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", Guid.NewGuid().ToString());
            c.DefaultRequestHeaders.Add("X-Test-UserId", Guid.NewGuid().ToString());
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[] { new PermissionScopeClaim(AppPermissions.AttendanceRead, false, [Guid.NewGuid()]) }));
        });
        var (hidden, _) =
            await otherBranch.GETAsync<GetRegularizationEndpoint, RegularizationIdRequest, EmptyResponse>(
                new() { Id = request.Id });
        hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}