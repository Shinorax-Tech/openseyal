using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Policies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Policies;

public class CreateAttendancePolicyTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreateAttendancePolicy_ValidDefaultPolicy_Succeeds()
    {
        await ExecuteDbContextAsync(async db =>
        {
            // Ensure no default policy exists to avoid conflict
            var existingDefault =
                await db.AttendancePolicies.FirstOrDefaultAsync(p =>
                    p.OrganizationId == DefaultOrganizationId && p.BranchId == null);

            if (existingDefault != null)
            {
                db.AttendancePolicies.Remove(existingDefault);
                await db.SaveChangesAsync();
            }
        });

        var req = new CreateAttendancePolicyRequest
        {
            BranchId = null,
            FullDayHours = 9m,
            HalfDayHours = 4.5m,
            OvertimeHours = null,
            AllowedPunchMethods = PunchMethod.Web | PunchMethod.Mobile,
            RequireLocationVerification = true,
            AllowEmployeeRegularization = true
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<CreateAttendancePolicyEndpoint, CreateAttendancePolicyRequest,
                    AttendancePolicyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.FullDayHours.ShouldBe(req.FullDayHours);
        res.IsDefault.ShouldBeTrue();
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        var (detailHttp, detail) =
            await client.GETAsync<GetAttendancePolicyEndpoint, GetAttendancePolicyRequest, AttendancePolicyResponse>(
                new() { Id = res.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonSerializer.Serialize(res).ShouldBe(JsonSerializer.Serialize(detail));

        var policy = await FindEntityAsync<AttendancePolicy>(res.Id);
        policy.ShouldNotBeNull();
        policy.BranchId.ShouldBeNull();
        policy.FullDayHours.ShouldBe(9m);
        policy.AllowedPunchMethods.ShouldBe(PunchMethod.Web | PunchMethod.Mobile);
        policy.RequireLocationVerification.ShouldBeTrue();
        policy.AllowEmployeeRegularization.ShouldBeTrue();
    }

    [Fact]
    public async Task CreateAttendancePolicy_ValidBranchPolicy_Succeeds()
    {
        var branch = new Branch
            { OrganizationId = DefaultOrganizationId, Name = "Creation Branch", Code = $"CB-{Guid.NewGuid():N}"[..10] };

        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(branch);
            await db.SaveChangesAsync();
        });

        var req = new CreateAttendancePolicyRequest
        {
            BranchId = branch.Id,
            FullDayHours = 8m,
            HalfDayHours = 4m,
            OvertimeHours = 2m
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<CreateAttendancePolicyEndpoint, CreateAttendancePolicyRequest,
                    AttendancePolicyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);

        var policy = await FindEntityAsync<AttendancePolicy>(res.Id);
        policy.ShouldNotBeNull();
        policy.BranchId.ShouldBe(branch.Id);
    }

    [Fact]
    public async Task CreateAttendancePolicy_ContinuousTracking_PersistsTelemetrySettings()
    {
        var request = new CreateAttendancePolicyRequest
        {
            FullDayHours = 8m,
            HalfDayHours = 4m,
            TrackingMode = LocationTrackingMode.Continuous,
            PingInterval = LocationPingInterval.FifteenMinutes,
            AutoCheckoutOnMissingPings = true
        };

        var client = CreateIdempotentClient();
        var (response, result) = await client.POSTAsync<CreateAttendancePolicyEndpoint,
                                     CreateAttendancePolicyRequest, AttendancePolicyResponse>(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var policy = await FindEntityAsync<AttendancePolicy>(result.Id);
        policy.ShouldNotBeNull();
        policy.TrackingMode.ShouldBe(LocationTrackingMode.Continuous);
        policy.LocationPingIntervalMinutes.ShouldBe((int)LocationPingInterval.FifteenMinutes);
        policy.AutoCheckoutOnMissingPings.ShouldBeTrue();
    }

    [Fact]
    public async Task CreateAttendancePolicy_InvalidTelemetryCombination_ReturnsBadRequest()
    {
        var client = CreateIdempotentClient();
        var (response, _) = await client.POSTAsync<CreateAttendancePolicyEndpoint,
                                CreateAttendancePolicyRequest, EmptyResponse>(
                                new()
                                {
                                    FullDayHours = 8m, HalfDayHours = 4m,
                                    TrackingMode = LocationTrackingMode.AtPunch,
                                    AutoCheckoutOnMissingPings = true
                                });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).ShouldContain("Auto-checkout is only available");
    }

    [Fact]
    public async Task CreateAttendancePolicy_DuplicateDefaultPolicy_ReturnsConflict()
    {
        await ExecuteDbContextAsync(async db =>
        {
            // Force a default policy into existence
            var existingDefault =
                await db.AttendancePolicies.FirstOrDefaultAsync(p =>
                    p.OrganizationId == DefaultOrganizationId && p.BranchId == null);

            if (existingDefault == null)
            {
                db.AttendancePolicies.Add(
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, BranchId = null, FullDayHours = 8m, HalfDayHours = 4m
                    });
                await db.SaveChangesAsync();
            }
        });

        var req = new CreateAttendancePolicyRequest
        {
            BranchId = null,
            FullDayHours = 8.5m,
            HalfDayHours = 4m
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.POSTAsync<CreateAttendancePolicyEndpoint, CreateAttendancePolicyRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("A default attendance policy already exists");
    }

    [Fact]
    public async Task CreateAttendancePolicy_ValidationFailure_ReturnsBadRequest()
    {
        var req = new CreateAttendancePolicyRequest
        {
            BranchId = null,
            FullDayHours = 8m,
            HalfDayHours = 8m // Invalid: Half day cannot equal or exceed Full day
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.POSTAsync<CreateAttendancePolicyEndpoint, CreateAttendancePolicyRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}