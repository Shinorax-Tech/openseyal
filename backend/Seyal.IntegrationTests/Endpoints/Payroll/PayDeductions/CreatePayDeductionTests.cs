using System.Net;
using System.Text.Json;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Features.Payroll.PayDeductions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.PayDeductions;

public class CreatePayDeductionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task CreatePayDeduction_ValidData_Succeeds()
    {
        var request = new CreatePayDeductionRequest
        {
            EmployeeId = DefaultEmployeeId,
            Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(10)),
            Days = 0.5m,
            Reason = "Half day unpaid leave"
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client
                .POSTAsync<CreatePayDeductionEndpoint, CreatePayDeductionRequest, PayDeductionResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.ConcurrencyToken.ShouldNotBeNullOrWhiteSpace();
        rsp.Headers.ETag!.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        var (detailHttp, detail) =
            await client.GETAsync<GetPayDeductionEndpoint, GetPayDeductionRequest, PayDeductionResponse>(
                new() { Id = res.Id });
        detailHttp.StatusCode.ShouldBe(HttpStatusCode.OK);
        JsonSerializer.Serialize(res).ShouldBe(JsonSerializer.Serialize(detail));

        res.Reason.ShouldBe(request.Reason);
        res.Days.ShouldBe(request.Days);

        var deduction = await FindEntityAsync<PayDeduction>(res.Id);
        deduction.ShouldNotBeNull();
        deduction.Days.ShouldBe(0.5m);
        deduction.Reason.ShouldBe("Half day unpaid leave");
        deduction.IsRevoked.ShouldBeFalse();
    }

    [Fact]
    public async Task CreatePayDeduction_ExceedingOneDayLimit_ReturnsBadRequest()
    {
        var targetDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(11));

        await ExecuteDbContextAsync(async db =>
        {
            db.PayDeductions.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    Date = targetDate,
                    Days = 0.5m,
                    Reason = "Morning missed"
                });
            await db.SaveChangesAsync();
        });

        var request = new CreatePayDeductionRequest
        {
            EmployeeId = DefaultEmployeeId,
            Date = targetDate,
            Days = 0.6m, // 0.5 + 0.6 = 1.1 (exceeds 1.0)
            Reason = "Afternoon missed"
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.POSTAsync<CreatePayDeductionEndpoint, CreatePayDeductionRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("cannot exceed 1.0 day");
    }

    [Fact]
    public async Task CreatePayDeduction_ValidationFailures_ReturnsBadRequest()
    {
        var request = new CreatePayDeductionRequest
        {
            EmployeeId = DefaultEmployeeId,
            Date = DateOnly.FromDateTime(DateTime.UtcNow),
            Days = 1.5m, // Exceeds individual record max 1.0
            Reason = ""  // Empty reason not allowed
        };

        var client = CreateIdempotentClient();

        var (rsp, _) =
            await client.POSTAsync<CreatePayDeductionEndpoint, CreatePayDeductionRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }
}