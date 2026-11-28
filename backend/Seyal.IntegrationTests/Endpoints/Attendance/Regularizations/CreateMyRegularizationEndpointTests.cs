using System.Net;
using System.Text;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Regularizations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Regularizations;

public class CreateMyRegularizationEndpointTests(SeyalAppFixture app) : RegularizationTestBase(app)
{
    [Fact]
    public async Task MissingIdempotencyKeyIsRejected()
    {
        var (http, _) = await CreateClient()
                            .POSTAsync<CreateMyRegularizationEndpoint, CreateRegularizationRequest, EmptyResponse>(
                                Input());
        http.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task UsesWorkDateBranchAfterTransfer()
    {
        var other = Guid.NewGuid();
        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(
                new()
                {
                    Id = other, OrganizationId = DefaultOrganizationId, Name = "New branch", Code = "NEW",
                    Timezone = "Asia/Kolkata"
                });
            var original = await db.EmployeeAssignments.SingleAsync(a => a.EmployeeId == DefaultEmployeeId);
            original.EffectiveTo = Today;
            db.EmployeeAssignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, BranchId = other,
                    EffectiveFrom = Today
                });
            db.AttendancePolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = other, AllowEmployeeRegularization = false
                });
            await db.SaveChangesAsync();
        });
        var historical = await SubmitAsync(Input(Today.AddDays(-1)));
        historical.BranchId.ShouldBe(DefaultBranchId);
        historical.Timezone.ShouldBe("UTC");
        var (http, _) = await CreateIdempotentClient()
                            .POSTAsync<CreateMyRegularizationEndpoint, CreateRegularizationRequest, EmptyResponse>(
                                Input());
        http.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task CreatesPendingWithCapturedBranchAndUtcTimes()
    {
        var client = CreateIdempotentClient();
        client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        var (http, body) =
            await client.POSTAsync<CreateMyRegularizationEndpoint, CreateRegularizationRequest, RegularizationResponse>(
                Input());
        http.StatusCode.ShouldBe(HttpStatusCode.Created);
        body.BranchId.ShouldBe(DefaultBranchId);
        body.BranchName.ShouldBe("Default HQ Branch");
        body.CheckIn.Kind.ShouldBe(DateTimeKind.Utc);
        body.ConcurrencyToken.ShouldNotBeEmpty();
        http.Headers.ETag.ShouldNotBeNull();
        (await FindEntityAsync<AttendanceRegularizationRequest>(body.Id)).ShouldNotBeNull();
        (await ExecuteDbContextAsync(db => db.AttendanceSessions.CountAsync())).ShouldBe(0);
    }

    [Theory, InlineData(-2, 201), InlineData(-3, 409), InlineData(1, 400)]
    public async Task EnforcesCalendarWindow(int offset, int status)
    {
        var (http, _) = await CreateIdempotentClient()
                            .POSTAsync<CreateMyRegularizationEndpoint, CreateRegularizationRequest, EmptyResponse>(
                                Input(Today.AddDays(offset)));
        ((int)http.StatusCode).ShouldBe(status);
    }

    [Fact]
    public async Task BranchDisableOverridesEnabledOrganizationDefault()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.AttendancePolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                    AllowEmployeeRegularization = false
                });
            await db.SaveChangesAsync();
        });
        var (http, _) = await CreateIdempotentClient()
                            .POSTAsync<CreateMyRegularizationEndpoint, CreateRegularizationRequest, EmptyResponse>(
                                Input());
        http.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Theory, InlineData("09:00:00Z", "17:00:00Z"),
     InlineData("09:00:00", "19:00:00"), InlineData("09:00:00", "08:00:00")]
    public async Task RejectsInvalidOrFuturePunches(string checkIn, string checkOut)
    {
        var http = await CreateIdempotentClient().PostAsync(
                       "/api/v1/attendance/regularizations/me",
                       new StringContent(
                           $$"""{"date":"2026-10-14","checkInTime":"{{checkIn}}","checkOutTime":"{{checkOut}}","reasonType":"Other","reason":"Correction"}""",
                           Encoding.UTF8,
                           "application/json"));
        http.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task RejectsDuplicateButAllowsAdjacentPendingIntervals()
    {
        await SubmitAsync(Input(start: 9, end: 12));
        var (http, _) = await CreateIdempotentClient()
                            .POSTAsync<CreateMyRegularizationEndpoint, CreateRegularizationRequest, EmptyResponse>(
                                Input(start: 11, end: 14));
        http.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await SubmitAsync(Input(start: 12, end: 17));
        (await ExecuteDbContextAsync(db => db.AttendanceRegularizationRequests.CountAsync())).ShouldBe(2);
    }

    [Fact]
    public async Task DuplicateSessionIsBlockedEvenForNonOverlappingProposals()
    {
        var session = await SeedSessionAsync(9, 10);
        await SubmitAsync(Input(start: 10, end: 11, session: session.Id));
        var (http, _) = await CreateIdempotentClient()
                            .POSTAsync<CreateMyRegularizationEndpoint, CreateRegularizationRequest, EmptyResponse>(
                                Input(start: 12, end: 13, session: session.Id));
        http.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task ConcurrentSubmissionsAllowOnlyOneOverlappingRequest()
    {
        var responses = await Task.WhenAll(
                            Enumerable.Range(0, 2).Select(async _ =>
                            {
                                var (http, _) = await CreateIdempotentClient()
                                                    .POSTAsync<CreateMyRegularizationEndpoint,
                                                        CreateRegularizationRequest, EmptyResponse>(Input());

                                return (int)http.StatusCode;
                            }));
        responses.Order().ShouldBe([201, 409]);
        (await ExecuteDbContextAsync(db => db.AttendanceRegularizationRequests.CountAsync())).ShouldBe(1);
    }

    [Fact]
    public async Task ReplayDoesNotCreateDuplicateRequest()
    {
        var client = CreateIdempotentClient();
        var (_, first) =
            await client.POSTAsync<CreateMyRegularizationEndpoint, CreateRegularizationRequest, RegularizationResponse>(
                Input());
        var (http, replay) =
            await client.POSTAsync<CreateMyRegularizationEndpoint, CreateRegularizationRequest, RegularizationResponse>(
                Input());
        http.StatusCode.ShouldBe(HttpStatusCode.Created);
        replay.Id.ShouldBe(first.Id);
        (await ExecuteDbContextAsync(db => db.AttendanceRegularizationRequests.CountAsync())).ShouldBe(1);
    }

    [Fact]
    public async Task DstCalendarWindowUsesLocalDates()
    {
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Branches.SingleAsync(b => b.Id == DefaultBranchId)).Timezone = "America/New_York";
            await db.SaveChangesAsync();
        });
        Clock.Setup(c => c.GetUtcNow()).Returns(new DateTimeOffset(2026, 11, 3, 4, 59, 59, TimeSpan.Zero));
        await SubmitAsync(Input(new(2026, 10, 31)));
    }

    [Theory, InlineData(2026, 11, 1, 1, 30), InlineData(2026, 3, 8, 2, 30)]
    public async Task RejectsAmbiguousAndMissingLocalTimes(int year, int month, int day, int hour, int minute)
    {
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Branches.SingleAsync(b => b.Id == DefaultBranchId)).Timezone = "America/New_York";
            await db.SaveChangesAsync();
        });
        var date = new DateOnly(year, month, day);
        Clock.Setup(c => c.GetUtcNow()).Returns(new DateTimeOffset(year, month, day + 1, 20, 0, 0, TimeSpan.Zero));
        var input = Input(date);
        input.CheckInTime = new(hour, minute);
        var (http, _) = await CreateIdempotentClient()
                            .POSTAsync<CreateMyRegularizationEndpoint, CreateRegularizationRequest, EmptyResponse>(
                                input);
        http.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Theory, InlineData(0, null, false), InlineData(0, 4, false), InlineData(22, 6, true)]
    public async Task CreatesWithMidnightOpenAndOvernightTimes(int start, int? end, bool overnight)
    {
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Branches.SingleAsync(b => b.Id == DefaultBranchId)).Timezone = "Asia/Kolkata";
            await db.SaveChangesAsync();
        });
        var input = Input(Today.AddDays(-1));
        input.CheckInTime = new(start, 0);
        input.CheckOutTime = end.HasValue ? new(end.Value, 0) : null;
        input.CheckOutDate = overnight ? Today : null;
        var response = await SubmitAsync(input);
        var stored = await FindEntityAsync<AttendanceRegularizationRequest>(response.Id);
        stored.ShouldNotBeNull();
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Asia/Kolkata");
        stored.CheckIn.ShouldBe(TimeZoneInfo.ConvertTimeToUtc(input.Date.ToDateTime(input.CheckInTime), zone));
        stored.CheckOut.ShouldBe(
            input.CheckOutTime.HasValue
                ? TimeZoneInfo.ConvertTimeToUtc(
                    (input.CheckOutDate ?? input.Date).ToDateTime(input.CheckOutTime.Value),
                    zone)
                : null);
        response.CheckIn.ShouldBe(stored.CheckIn);
        response.CheckOut.ShouldBe(stored.CheckOut);
    }

    [Theory, InlineData(""), InlineData("\"checkInTime\":null,"),
     InlineData("\"checkInTime\":\"2026-10-14T09:00:00Z\",")]
    public async Task RejectsMissingOrMalformedTime(string timeProperty)
    {
        var client = CreateIdempotentClient();
        var url = client.GetTestUrlFor<CreateMyRegularizationEndpoint>(Input(), true);
        var http = await client.PostAsync(
                       url,
                       new StringContent(
                           $$"""{"date":"2026-10-14",{{timeProperty}}"reasonType":"Other","reason":"Correction"}""",
                           Encoding.UTF8,
                           "application/json"));
        http.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ExecuteDbContextAsync(db => db.AttendanceRegularizationRequests.CountAsync())).ShouldBe(0);
    }

    [Theory, InlineData(-1, 17), InlineData(0, 9), InlineData(1, null)]
    public async Task RejectsInvalidCheckoutDateOrTime(int dayOffset, int? end)
    {
        var input = Input();
        input.CheckOutDate = Today.AddDays(dayOffset);
        input.CheckOutTime = end.HasValue ? new(end.Value, 0) : null;
        var (http, _) = await CreateIdempotentClient()
                            .POSTAsync<CreateMyRegularizationEndpoint, CreateRegularizationRequest, EmptyResponse>(
                                input);
        http.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ExecuteDbContextAsync(db => db.AttendanceRegularizationRequests.CountAsync())).ShouldBe(0);
    }
}