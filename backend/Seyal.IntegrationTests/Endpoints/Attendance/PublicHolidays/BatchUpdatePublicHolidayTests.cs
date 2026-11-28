using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.PublicHolidays;
using Seyal.Features.Common;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Attendance.PublicHolidays;

public class BatchUpdatePublicHolidayTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task BatchUpdatePublicHoliday_ValidUpdates_Succeeds()
    {
        var h1 = new PublicHoliday
        {
            OrganizationId = DefaultOrganizationId, Name = "BatchH1_Old", Date = new(2026, 4, 1),
            Type = PublicHolidayType.Mandatory
        };

        var ifMatch = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            db.PublicHolidays.Add(h1);
            await db.SaveChangesAsync();

            var freshH1 = await db.PublicHolidays.AsNoTracking().FirstAsync(h => h.Id == h1.Id);
            ifMatch = ConcurrencyTokenHelper.ToHeader(freshH1.xmin);
        });

        var req = new BatchUpdatePublicHolidayRequest
        {
            Updates =
            [
                new()
                {
                    Id = h1.Id,
                    IfMatch = ifMatch,
                    Name = "BatchH1_New",
                    Date = new(2026, 4, 2),
                    Type = PublicHolidayType.Optional
                }
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .PATCHAsync<BatchUpdatePublicHolidayEndpoint, BatchUpdatePublicHolidayRequest,
                    BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.Successful.Count.ShouldBe(1);

        var updated = await FindEntityAsync<PublicHoliday>(h1.Id);
        updated.ShouldNotBeNull();
        updated.Name.ShouldBe("BatchH1_New");
        updated.Date.ShouldBe(new(2026, 4, 2));
        updated.Type.ShouldBe(PublicHolidayType.Optional);
    }

    [Fact]
    public async Task BatchUpdatePublicHoliday_MixedSuccess_ReturnsPartialSuccess()
    {
        var hValid = new PublicHoliday
        {
            OrganizationId = DefaultOrganizationId, Name = "Target Valid", Date = new(2026, 5, 1),
            Type = PublicHolidayType.Mandatory
        };
        var hClash = new PublicHoliday
        {
            OrganizationId = DefaultOrganizationId, Name = "Target Clash", Date = new(2026, 5, 2),
            Type = PublicHolidayType.Mandatory
        };
        var hExisting = new PublicHoliday
        {
            OrganizationId = DefaultOrganizationId, Name = "Taken Name", Date = new(2026, 5, 3),
            Type = PublicHolidayType.Mandatory
        };
        var hConcurrency = new PublicHoliday
        {
            OrganizationId = DefaultOrganizationId, Name = "Target Concurrency", Date = new(2026, 5, 4),
            Type = PublicHolidayType.Mandatory
        };

        var tokenValid = string.Empty;
        var tokenClash = string.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            await db.PublicHolidays.AddRangeAsync(hValid, hClash, hExisting, hConcurrency);
            await db.SaveChangesAsync();

            var freshValid = await db.PublicHolidays.AsNoTracking().FirstAsync(h => h.Id == hValid.Id);
            var freshClash = await db.PublicHolidays.AsNoTracking().FirstAsync(h => h.Id == hClash.Id);

            tokenValid = ConcurrencyTokenHelper.ToHeader(freshValid.xmin);
            tokenClash = ConcurrencyTokenHelper.ToHeader(freshClash.xmin);
        });

        var fakeId = Guid.NewGuid();

        var req = new BatchUpdatePublicHolidayRequest
        {
            Updates =
            [
                new()
                {
                    Id = hValid.Id, IfMatch = tokenValid, Name = "Updated Name", Date = hValid.Date, Type = hValid.Type
                }, // Index 0: OK
                new()
                {
                    Id = hClash.Id, IfMatch = tokenClash, Name = hExisting.Name, Date = hExisting.Date,
                    Type = hExisting.Type
                }, // Index 1: Duplicate (409)
                new()
                {
                    Id = hConcurrency.Id, IfMatch = ConcurrencyTokenHelper.ToHeader(999999), Name = "New Name",
                    Date = hConcurrency.Date, Type = hConcurrency.Type
                }, // Index 2: Concurrency Mismatch on Save (412)
                new()
                {
                    Id = fakeId, IfMatch = "\"fake\"", Name = "Ghost", Date = new(2026, 1, 1),
                    Type = PublicHolidayType.Optional
                } // Index 3: Not Found (404)
            ]
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .PATCHAsync<BatchUpdatePublicHolidayEndpoint, BatchUpdatePublicHolidayRequest,
                    BatchOperationResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.MultiStatus);
        res.ShouldNotBeNull();
        res.TotalProcessed.ShouldBe(4);
        res.Successful.Count.ShouldBe(1);
        res.Failed.Count.ShouldBe(3);

        res.Successful.Any(s => s.Index == 0).ShouldBeTrue();

        var duplicateFailure = res.Failed.First(f => f.Index == 1);
        duplicateFailure.Status.ShouldBe(409);

        var concurrencyFailure = res.Failed.First(f => f.Index == 2);
        concurrencyFailure.Status.ShouldBe(412); // Token format was valid, but EF rejected the stale row version

        var notFoundFailure = res.Failed.First(f => f.Index == 3);
        notFoundFailure.Status.ShouldBe(404);
    }
}