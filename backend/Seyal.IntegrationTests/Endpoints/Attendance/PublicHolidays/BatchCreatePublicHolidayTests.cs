using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.PublicHolidays;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.PublicHolidays;

public class BatchCreatePublicHolidayTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchCreatePublicHoliday_ValidItems_Succeeds()
    {
        var suffix = Guid.NewGuid().ToString("N")[..6];

        var req = new BatchCreatePublicHolidayRequest
        {
            Holidays =
            [
                new()
                {
                    Name = $"B_Holiday1_{suffix}", Date = new(2026, 3, 1), Type = PublicHolidayType.Mandatory
                },
                new()
                {
                    Name = $"B_Holiday2_{suffix}", Date = new(2026, 3, 2), Type = PublicHolidayType.Optional
                }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchCreatePublicHolidayEndpoint, BatchCreatePublicHolidayRequest,
                    BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.Successful.Count.ShouldBe(2);

        var count = await ExecuteDbContextAsync(async db =>
                        await db.PublicHolidays.CountAsync(h => h.Name.Contains(suffix)));
        count.ShouldBe(2);
    }

    [Fact]
    public async Task BatchCreatePublicHoliday_MixedSuccess_ReturnsPartialSuccess()
    {
        var date = new DateOnly(2026, 4, 1);
        var existingName = "Existing Holiday";

        await ExecuteDbContextAsync(async db =>
        {
            db.PublicHolidays.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, Name = existingName, Date = date,
                    Type = PublicHolidayType.Mandatory
                });
            await db.SaveChangesAsync();
        });

        var req = new BatchCreatePublicHolidayRequest
        {
            Holidays =
            [
                new()
                {
                    Name = "Valid Holiday", Date = new(2026, 4, 2), Type = PublicHolidayType.Mandatory
                }, // Index 0: OK
                new()
                {
                    Name = existingName, Date = date, Type = PublicHolidayType.Mandatory
                }, // Index 1: Duplicate (409)
                new()
                {
                    Name = "", Date = new(2026, 4, 3), Type = PublicHolidayType.Optional
                } // Index 2: Invalid Name (400)
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<BatchCreatePublicHolidayEndpoint, BatchCreatePublicHolidayRequest,
                    BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(3);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(2);

        res.Successful.Any(s => s.Index == 0).ShouldBeTrue();

        var duplicateFailure = res.Failed.First(f => f.Index == 1);
        duplicateFailure.Status.ShouldBe(409);
        duplicateFailure.Errors.ShouldContainKey("Duplicate");

        var validationFailure = res.Failed.First(f => f.Index == 2);
        validationFailure.Status.ShouldBe(400);
        validationFailure.Errors.ShouldContainKey("name");
    }
}