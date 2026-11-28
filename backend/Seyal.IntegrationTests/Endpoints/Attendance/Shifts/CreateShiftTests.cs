using System.Net;
using System.Text.Json;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Shifts;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Shifts;

public class CreateShiftTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateShift_ValidRequest_Succeeds()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var request = new CreateShiftRequest
        {
            Name = $"Morning Shift {suffix}",
            StartTime = new(8, 0),
            EndTime = new(16, 0),
            GracePeriodMinutes = 15,
            IsFlexibleHours = true,
            IsRemoteAllowed = true
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.POSTAsync<CreateShiftEndpoint, CreateShiftRequest, ShiftResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag.ShouldNotBeNull();
        rsp.Headers.ETag.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        res.Id.ShouldNotBe(Guid.Empty);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        var (detailHttp, detail) =
            await client.GETAsync<GetShiftEndpoint, GetShiftRequest, ShiftResponse>(new() { Id = res.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonSerializer.Serialize(res).ShouldBe(JsonSerializer.Serialize(detail));

        res.Name.ShouldBe(request.Name);
        res.StartTime.ShouldBe(request.StartTime);
        res.EndTime.ShouldBe(request.EndTime);

        var shift = await FindEntityAsync<Shift>(res.Id);

        shift.ShouldNotBeNull();
        shift.Name.ShouldBe($"Morning Shift {suffix}");
        shift.StartTime.ShouldBe(new(8, 0));
        shift.EndTime.ShouldBe(new(16, 0));
        shift.GracePeriodMinutes.ShouldBe(15);
        shift.IsFlexibleHours.ShouldBeTrue();
        shift.IsRemoteAllowed.ShouldBeTrue();
    }

    [Fact]
    public async Task CreateShift_DuplicateName_ReturnsConflict()
    {
        var duplicateName = $"ClashShift-{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            db.Shifts.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    Name = duplicateName,
                    StartTime = new(9, 0),
                    EndTime = new(17, 0)
                });
            await db.SaveChangesAsync();
        });

        var request = new CreateShiftRequest
        {
            Name = duplicateName,
            StartTime = new(9, 0),
            EndTime = new(17, 0)
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<CreateShiftEndpoint, CreateShiftRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("A shift with this name already exists");
    }

    [Fact]
    public async Task CreateShift_ValidationFailure_ReturnsBadRequest()
    {
        var request = new CreateShiftRequest
        {
            Name = "", // Empty name
            StartTime = new(9, 0),
            EndTime = new(17, 0),
            GracePeriodMinutes = -5 // Negative grace period
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<CreateShiftEndpoint, CreateShiftRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}