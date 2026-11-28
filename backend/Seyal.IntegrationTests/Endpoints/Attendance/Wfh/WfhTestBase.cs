using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Wfh;
using Seyal.IntegrationTests.Setup;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Wfh;

public abstract class WfhTestBase(SeyalAppFixture app) : SeyalTestBase(app)
{
    protected static readonly DateOnly Today = new(2026, 10, 8);
    protected override bool SeedApprovalConfiguration => true;

    protected override async ValueTask SetupAsync()
    {
        var clock = new Mock<TimeProvider>();
        clock.Setup(t => t.GetUtcNow()).Returns(new DateTimeOffset(2026, 10, 8, 9, 0, 0, TimeSpan.Zero));
        SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = clock.Object;
        await base.SetupAsync();
    }

    protected async Task<WfhPolicy> SeedPolicyAsync(decimal allotted = 4,
                                                    bool approval = true,
                                                    WfhAllocationPeriod period = WfhAllocationPeriod.Monthly,
                                                    int resetMonth = 1)
    {
        var policy = new WfhPolicy
        {
            OrganizationId = DefaultOrganizationId, AllottedDays = allotted,
            Period = period, ResetMonth = resetMonth, RequireManagerApproval = approval
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.WfhPolicies.Add(policy);
            await db.SaveChangesAsync();
        });

        return policy;
    }

    protected async Task<WfhRequest> SeedRequestAsync(RequestStatus status = RequestStatus.Pending,
                                                      DateOnly? date = null)
    {
        var day = date ?? Today;
        var (start, end) = WfhRules.Bounds(WfhAllocationPeriod.Monthly, day);
        var balance = new WfhBalance
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
            Period = WfhAllocationPeriod.Monthly, PeriodStart = start, PeriodEnd = end,
            AllottedDays = 4, PendingDays = status == RequestStatus.Pending ? 1 : 0,
            UsedDays = status == RequestStatus.Approved ? 1 : 0
        };
        var request = new WfhRequest
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
            StartDate = day, EndDate = day, TotalDays = 1, Reason = "Remote assignment", Status = status
        };
        request.Allocations.Add(
            new()
            {
                OrganizationId = DefaultOrganizationId,
                Days = 1, Balance = balance
            });
        await ExecuteDbContextAsync(async db =>
        {
            db.WfhRequests.Add(request);
            await db.SaveChangesAsync();
        });

        return request;
    }

    protected async Task<string> TokenAsync(Guid requestId)
        => await ExecuteDbContextAsync(db =>
               db.WfhRequests.AsNoTracking().Where(r => r.Id == requestId)
                 .Select(r => r.xmin.ToString()).SingleAsync());

    protected async Task<WfhRequestResponse> SubmitAsync(DateOnly? day = null)
    {
        var client = CreateIdempotentClient();
        var (response, request) =
            await client.POSTAsync<CreateMyWfhRequestEndpoint, CreateWfhRequest, WfhRequestResponse>(
                new() { StartDate = day ?? Today, EndDate = day ?? Today, Reason = "Remote assignment" });

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(await response.Content.ReadAsStringAsync());

        return request;
    }
}