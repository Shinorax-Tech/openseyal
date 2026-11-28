using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Policies;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Policies;

public class UpdateAttendancePolicyTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task UpdateAttendancePolicy_ValidRequest_Succeeds()
    {
        var policy = new AttendancePolicy
        {
            OrganizationId = DefaultOrganizationId,
            FullDayHours = 8m,
            HalfDayHours = 4m
        };

        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendancePolicies.Add(policy);
            await db.SaveChangesAsync();

            var freshPolicy = await db.AttendancePolicies.AsNoTracking().FirstAsync(p => p.Id == policy.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshPolicy.xmin);
        });

        var req = new UpdateAttendancePolicyRequest
        {
            Id = policy.Id,
            FullDayHours = 9m,
            HalfDayHours = 4.5m,
            OvertimeHours = 2m,
            AllowedPunchMethods = PunchMethod.Mobile | PunchMethod.Location,
            RequireLocationVerification = true,
            AllowEmployeeRegularization = true,
            TrackingMode = LocationTrackingMode.Continuous,
            PingInterval = LocationPingInterval.TenMinutes,
            AutoCheckoutOnMissingPings = true
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, response) =
            await client
                .PATCHAsync<UpdateAttendancePolicyEndpoint, UpdateAttendancePolicyRequest, AttendancePolicyResponse>(
                    req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.ShouldNotBeNull();
        response!.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();

        var updatedPolicy = await FindEntityAsync<AttendancePolicy>(policy.Id);
        updatedPolicy.ShouldNotBeNull();
        updatedPolicy.FullDayHours.ShouldBe(9m);
        updatedPolicy.OvertimeHours.ShouldBe(2m);
        updatedPolicy.AllowedPunchMethods.ShouldBe(PunchMethod.Mobile | PunchMethod.Location);
        updatedPolicy.RequireLocationVerification.ShouldBeTrue();
        updatedPolicy.AllowEmployeeRegularization.ShouldBeTrue();
        updatedPolicy.TrackingMode.ShouldBe(LocationTrackingMode.Continuous);
        updatedPolicy.LocationPingIntervalMinutes.ShouldBe((int)LocationPingInterval.TenMinutes);
        updatedPolicy.AutoCheckoutOnMissingPings.ShouldBeTrue();
    }

    [Fact]
    public async Task UpdateAttendancePolicy_TargetingOccupiedBranch_ReturnsConflict()
    {
        var branchA = new Branch
            { OrganizationId = DefaultOrganizationId, Name = "Branch A", Code = $"BA-{Guid.NewGuid():N}"[..10] };
        var branchB = new Branch
            { OrganizationId = DefaultOrganizationId, Name = "Branch B", Code = $"BB-{Guid.NewGuid():N}"[..10] };

        var policyA = new AttendancePolicy
            { OrganizationId = DefaultOrganizationId, BranchId = branchA.Id, FullDayHours = 8m, HalfDayHours = 4m };
        var policyB = new AttendancePolicy
            { OrganizationId = DefaultOrganizationId, BranchId = branchB.Id, FullDayHours = 8m, HalfDayHours = 4m };

        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            await db.Branches.AddRangeAsync(branchA, branchB);
            await db.AttendancePolicies.AddRangeAsync(policyA, policyB);
            await db.SaveChangesAsync();

            var freshPolicyA = await db.AttendancePolicies.AsNoTracking().FirstAsync(p => p.Id == policyA.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshPolicyA.xmin);
        });

        var req = new UpdateAttendancePolicyRequest
        {
            Id = policyA.Id,
            BranchId = branchB.Id, // Attempting to steal Branch B's slot
            FullDayHours = 8m,
            HalfDayHours = 4m
        };

        var client = CreateIdempotentClient(ifMatch);

        var (rsp, _) =
            await client.PATCHAsync<UpdateAttendancePolicyEndpoint, UpdateAttendancePolicyRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("The selected branch already has an attendance policy.");
    }

    [Fact]
    public async Task UpdateAttendancePolicy_InvalidIfMatch_ReturnsPreconditionFailed()
    {
        var policy = new AttendancePolicy
            { OrganizationId = DefaultOrganizationId, FullDayHours = 8m, HalfDayHours = 4m };

        await ExecuteDbContextAsync(async db =>
        {
            db.AttendancePolicies.Add(policy);
            await db.SaveChangesAsync();
        });

        var req = new UpdateAttendancePolicyRequest
        {
            Id = policy.Id,
            FullDayHours = 9m,
            HalfDayHours = 4.5m
        };

        var invalidIfMatch = ConcurrencyTokenHelper.ToHeader(999999);
        var client = CreateIdempotentClient(invalidIfMatch);

        var (rsp, _) =
            await client.PATCHAsync<UpdateAttendancePolicyEndpoint, UpdateAttendancePolicyRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
    }
}