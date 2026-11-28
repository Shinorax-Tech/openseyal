using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Shifts;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Shifts;

public class UpdateShiftTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData("invalid", HttpStatusCode.BadRequest), InlineData("\"0\"", HttpStatusCode.PreconditionFailed)]
    public async Task UpdateShift_InvalidVersion_ReturnsProblemDetailsWithoutChanges(string header,
        HttpStatusCode status)
    {
        var shift = new Shift
        {
            OrganizationId = DefaultOrganizationId, Name = $"Version-{Guid.NewGuid():N}",
            StartTime = new(9, 0), EndTime = new(17, 0)
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.Shifts.Add(shift);
            await db.SaveChangesAsync();
        });
        using var client = CreateIdempotentClient(header);
        var (response, _) = await client.PATCHAsync<UpdateShiftEndpoint, UpdateShiftRequest, EmptyResponse>(
                                new()
                                {
                                    Id = shift.Id, Name = shift.Name,
                                    StartTime = shift.StartTime, EndTime = shift.EndTime
                                });

        response.StatusCode.ShouldBe(status);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        (await response.Content.ReadAsStringAsync()).ShouldContain(
            status == HttpStatusCode.BadRequest
                ? "Invalid or missing If-Match header."
                : "The resource or a dependency changed concurrently.");
        await ExecuteDbContextAsync(async db =>
        {
            var persisted = await db.Shifts.AsNoTracking().SingleAsync(s => s.Id == shift.Id);
            persisted.xmin.ShouldBe(shift.xmin);
            persisted.Name.ShouldBe(shift.Name);
        });
    }

    [Fact]
    public async Task UpdateShift_ValidRequest_Succeeds()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var shift = new Shift
        {
            OrganizationId = DefaultOrganizationId,
            Name = $"Old Name {suffix}",
            StartTime = new(9, 0),
            EndTime = new(17, 0),
            GracePeriodMinutes = 10
        };

        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            db.Shifts.Add(shift);
            await db.SaveChangesAsync();

            var freshShift = await db.Shifts.AsNoTracking().FirstAsync(s => s.Id == shift.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshShift.xmin);
        });

        var request = new UpdateShiftRequest
        {
            Id = shift.Id,
            Name = $"New Name {suffix}",
            StartTime = new(10, 0),
            EndTime = new(18, 0),
            GracePeriodMinutes = 20,
            IsFlexibleHours = true,
            IsRemoteAllowed = true
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, response) = await client.PATCHAsync<UpdateShiftEndpoint, UpdateShiftRequest, ShiftResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.ShouldNotBeNull();
        response!.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag.ShouldNotBeNull();
        rsp.Headers.ETag.Tag.ShouldBe($"\"{response.ConcurrencyToken}\"");

        var updated = await FindEntityAsync<Shift>(shift.Id);
        updated.ShouldNotBeNull();
        updated.Name.ShouldBe($"New Name {suffix}");
        updated.StartTime.ShouldBe(new(10, 0));
        updated.EndTime.ShouldBe(new(18, 0));
        updated.GracePeriodMinutes.ShouldBe(20);
        updated.IsFlexibleHours.ShouldBeTrue();
        updated.IsRemoteAllowed.ShouldBeTrue();
    }

    [Fact]
    public async Task UpdateShift_DuplicateName_ReturnsConflict()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var existingShift = new Shift
        {
            OrganizationId = DefaultOrganizationId, Name = $"Taken-{suffix}", StartTime = new(9, 0),
            EndTime = new(17, 0)
        };
        var targetShift = new Shift
        {
            OrganizationId = DefaultOrganizationId, Name = $"Target-{suffix}", StartTime = new(9, 0),
            EndTime = new(17, 0)
        };

        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            await db.Shifts.AddRangeAsync(existingShift, targetShift);
            await db.SaveChangesAsync();

            var freshTarget = await db.Shifts.AsNoTracking().FirstAsync(s => s.Id == targetShift.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshTarget.xmin);
        });

        var request = new UpdateShiftRequest
        {
            Id = targetShift.Id,
            Name = $"Taken-{suffix}", // Attempting to steal existing shift's name
            StartTime = new(9, 0),
            EndTime = new(17, 0)
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) = await client.PATCHAsync<UpdateShiftEndpoint, UpdateShiftRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Another shift with this name already exists");
    }

    [Fact]
    public async Task UpdateShift_ConcurrencyMismatch_ReturnsPreconditionFailed()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];
        var shift = new Shift
        {
            OrganizationId = DefaultOrganizationId, Name = $"Concurrency-{suffix}", StartTime = new(9, 0),
            EndTime = new(17, 0)
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Shifts.Add(shift);
            await db.SaveChangesAsync();
        });

        var invalidIfMatch = ConcurrencyTokenHelper.ToHeader(999999);

        var request = new UpdateShiftRequest
        {
            Id = shift.Id,
            Name = $"Changed-{suffix}",
            StartTime = new(9, 0),
            EndTime = new(17, 0)
        };

        var client = CreateIdempotentClient(invalidIfMatch);

        var (rsp, _) = await client.PATCHAsync<UpdateShiftEndpoint, UpdateShiftRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}