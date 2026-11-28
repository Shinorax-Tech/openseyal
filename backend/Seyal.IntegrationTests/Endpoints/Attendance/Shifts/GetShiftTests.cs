using System.Net;
using System.Text.Json;
using FastEndpoints;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Features.Attendance.Shifts;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Shifts;

public class GetShiftTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetShift_ValidId_ReturnsExpectedShift()
    {
        var shift = new Shift
        {
            OrganizationId = DefaultOrganizationId,
            Name = $"Day Shift {Guid.NewGuid():N}",
            StartTime = new(9, 0),
            EndTime = new(17, 0),
            GracePeriodMinutes = 10,
            IsFlexibleHours = true,
            IsRemoteAllowed = true
        };

        await ExecuteDbContextAsync(async db =>
        {
            db.Shifts.Add(shift);
            await db.SaveChangesAsync();
        });

        var request = new GetShiftRequest { Id = shift.Id };
        var client = CreateClient();

        var (rsp, res) = await client.GETAsync<GetShiftEndpoint, GetShiftRequest, ShiftResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        rsp.Headers.ETag.ShouldNotBeNull();
        rsp.Headers.ETag.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        res.Id.ShouldBe(shift.Id);
        res.Name.ShouldBe(shift.Name);
        res.StartTime.ShouldBe(new(9, 0));
        res.EndTime.ShouldBe(new(17, 0));
        res.GracePeriodMinutes.ShouldBe(10);
        res.IsFlexibleHours.ShouldBeTrue();
        res.IsRemoteAllowed.ShouldBeTrue();
        res.ConcurrencyToken.ShouldNotBeNullOrEmpty();
    }

    [Fact]
    public async Task GetShift_EtagSupportsUpdateAndRejectsStaleDelete()
    {
        var shift = new Shift
        {
            OrganizationId = DefaultOrganizationId, Name = $"Conditional-{Guid.NewGuid():N}",
            StartTime = new(9, 0), EndTime = new(17, 0)
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.Shifts.Add(shift);
            await db.SaveChangesAsync();
        });
        var client = CreateClient();
        var (read, _) =
            await client.GETAsync<GetShiftEndpoint, GetShiftRequest, ShiftResponse>(new() { Id = shift.Id });
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        read.Headers.ETag.ShouldNotBeNull();
        var originalEtag = read.Headers.ETag.ToString();

        var (updated, _) = await CreateIdempotentClient(originalEtag)
                               .PATCHAsync<UpdateShiftEndpoint, UpdateShiftRequest, ShiftResponse>(
                                   new()
                                   {
                                       Id = shift.Id, Name = shift.Name + " updated", StartTime = new(10, 0),
                                       EndTime = new(18, 0),
                                       IsFlexibleHours = true
                                   },
                                   populateHeaders: false);
        updated.StatusCode.ShouldBe(HttpStatusCode.OK);

        var (freshRead, fresh) = await client
                                     .GETAsync<GetShiftEndpoint, GetShiftRequest, ShiftResponse>(
                                         new() { Id = shift.Id });
        freshRead.StatusCode.ShouldBe(HttpStatusCode.OK);
        freshRead.Headers.ETag.ShouldNotBeNull();
        freshRead.Headers.ETag.Tag.ShouldBe($"\"{fresh.ConcurrencyToken}\"");
        freshRead.Headers.ETag.ToString().ShouldNotBe(originalEtag);

        var (staleDelete, _) = await CreateIdempotentClient(originalEtag)
                                   .DELETEAsync<DeleteShiftEndpoint, DeleteShiftRequest, EmptyResponse>(
                                       new() { Id = shift.Id },
                                       false);
        staleDelete.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);
        var (deleted, _) = await CreateIdempotentClient(freshRead.Headers.ETag.ToString())
                               .DELETEAsync<DeleteShiftEndpoint, DeleteShiftRequest, EmptyResponse>(
                                   new() { Id = shift.Id },
                                   false);
        deleted.StatusCode.ShouldBe(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task GetShift_OutsideBranchScope_ReturnsNotFound()
    {
        var otherShift = new Shift
        {
            OrganizationId = DefaultOrganizationId,
            Name = "Other Organization Shift",
            StartTime = new(8, 0),
            EndTime = new(16, 0)
        };

        await ExecuteDbContextAsync(async db =>
        {
            var otherBranch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Other", Code = "OTHER" };
            db.Branches.Add(otherBranch);
            otherShift.BranchId = otherBranch.Id;
            db.Shifts.Add(otherShift);
            await db.SaveChangesAsync();
        });

        var request = new GetShiftRequest { Id = otherShift.Id };
        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-Permissions", AppPermissions.AttendanceRead);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[] { new PermissionScopeClaim(AppPermissions.AttendanceRead, false, [DefaultBranchId]) }));
        });

        var (rsp, _) = await client.GETAsync<GetShiftEndpoint, GetShiftRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        rsp.Headers.ETag.ShouldBeNull();
    }
}