using System.Net;
using FastEndpoints;
using Seyal.Domain.Enums;
using Seyal.Features.LeaveManagement.Requests;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Requests;

public class CalculateLeaveCostTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private static (DateOnly Friday, DateOnly Saturday, DateOnly Sunday, DateOnly Monday) GetDeterministicDates()
        => (
               new(2026, 11, 6), // Friday (Working Day)
               new(2026, 11, 7), // Saturday (Rest Day)
               new(2026, 11, 8), // Sunday (Rest Day)
               new(2026, 11, 9)  // Monday (Working Day)
           );

    [Fact]
    public async Task CalculateLeaveCost_WeekendSpan_SkipsRestDays()
    {
        var (friday, saturday, sunday, monday) = GetDeterministicDates();

        var req = new CalculateLeaveCostRequest
        {
            StartDate = friday,
            EndDate = monday,
            Type = LeaveType.Earned,
            IsHalfDay = false
        };

        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<CalculateLeaveCostEndpoint, CalculateLeaveCostRequest, CalculateLeaveCostResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.TotalDeductibleDays.ShouldBe(2.0m);
        res.Days.Select(d => (d.Date, d.Cost, d.Reason)).ShouldBe(
            new[]
            {
                (friday, 1m, "WorkingDay"),
                (saturday, 0m, "Weekend"),
                (sunday, 0m, "Weekend"),
                (monday, 1m, "WorkingDay")
            });
        res.Days.Sum(d => d.Cost).ShouldBe(res.TotalDeductibleDays);
    }

    [Fact]
    public async Task CalculateLeaveCost_WithMandatoryHoliday_SkipsHoliday()
    {
        var (friday, _, _, monday) = GetDeterministicDates();

        await ExecuteDbContextAsync(async db =>
        {
            db.PublicHolidays.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    Name = "Acme Thanksgiving",
                    Date = monday,
                    Type = PublicHolidayType.Mandatory
                });
            await db.SaveChangesAsync();
        });

        var req = new CalculateLeaveCostRequest
        {
            StartDate = friday,
            EndDate = monday,
            Type = LeaveType.Earned,
            IsHalfDay = false
        };

        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<CalculateLeaveCostEndpoint, CalculateLeaveCostRequest, CalculateLeaveCostResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.TotalDeductibleDays.ShouldBe(1.0m);
        res.Days.Count.ShouldBe(4);
        res.Days.Last().Date.ShouldBe(monday);
        res.Days.Last().Cost.ShouldBe(0m);
        res.Days.Last().Reason.ShouldBe("Holiday: Acme Thanksgiving");
        res.Days.Sum(d => d.Cost).ShouldBe(res.TotalDeductibleDays);
    }

    [Fact]
    public async Task CalculateLeaveCost_OptionalHoliday_ValidDate_Succeeds()
    {
        var (_, _, _, monday) = GetDeterministicDates();

        await ExecuteDbContextAsync(async db =>
        {
            db.PublicHolidays.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    Name = "Optional Founder's Day",
                    Date = monday,
                    Type = PublicHolidayType.Optional
                });
            await db.SaveChangesAsync();
        });

        var req = new CalculateLeaveCostRequest
        {
            StartDate = monday,
            EndDate = monday,
            Type = LeaveType.OptionalHoliday,
            IsHalfDay = false
        };

        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<CalculateLeaveCostEndpoint, CalculateLeaveCostRequest, CalculateLeaveCostResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.TotalDeductibleDays.ShouldBe(1.0m);
        res.Days.Select(d => (d.Date, d.Cost, d.Reason)).ShouldBe(
            new[]
            {
                (monday, 1m, "Holiday: Optional Founder's Day")
            });
    }

    [Fact]
    public async Task CalculateLeaveCost_HalfDay_ReturnsHalfDayBreakdown()
    {
        var (friday, _, _, _) = GetDeterministicDates();
        var client = CreateClient();
        var (rsp, res) = await client
                             .GETAsync<CalculateLeaveCostEndpoint, CalculateLeaveCostRequest,
                                 CalculateLeaveCostResponse>(
                                 new()
                                 {
                                     StartDate = friday, EndDate = friday, Type = LeaveType.Earned, IsHalfDay = true
                                 });

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.TotalDeductibleDays.ShouldBe(0.5m);
        res.Days.Select(d => (d.Date, d.Cost, d.Reason)).ShouldBe(
            new[]
            {
                (friday, 0.5m, "WorkingDay")
            });
    }

    [Fact]
    public async Task CalculateLeaveCost_OptionalHoliday_UnseededDate_ReturnsBadRequest()
    {
        var (_, _, _, monday) = GetDeterministicDates();

        var req = new CalculateLeaveCostRequest
        {
            StartDate = monday,
            EndDate = monday,
            Type = LeaveType.OptionalHoliday,
            IsHalfDay = false
        };

        var client = CreateClient();

        var (rsp, _) = await client.GETAsync<CalculateLeaveCostEndpoint, CalculateLeaveCostRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        rsp.Content.Headers.ContentType!.MediaType.ShouldBe("application/problem+json");
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("no Optional Public Holiday is defined for this date");
    }
}