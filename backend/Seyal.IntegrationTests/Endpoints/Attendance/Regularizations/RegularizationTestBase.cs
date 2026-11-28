using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Regularizations;
using Seyal.IntegrationTests.Setup;

namespace Seyal.IntegrationTests.Endpoints.Attendance.Regularizations;

public abstract class RegularizationTestBase(SeyalAppFixture app) : SeyalTestBase(app)
{
    protected static readonly DateOnly Today = new(2026, 10, 14);
    protected override bool SeedApprovalConfiguration => true;
    protected Mock<TimeProvider> Clock { get; } = new();

    protected override async ValueTask SetupAsync()
    {
        Clock.Setup(c => c.GetUtcNow()).Returns(new DateTimeOffset(2026, 10, 14, 18, 0, 0, TimeSpan.Zero));
        SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = Clock.Object;
        await base.SetupAsync();
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Branches.SingleAsync(b => b.Id == DefaultBranchId)).Timezone = "UTC";
            db.AttendancePolicies.Add(
                new() { OrganizationId = DefaultOrganizationId, AllowEmployeeRegularization = true });
            await db.SaveChangesAsync();
        });
    }

    protected static CreateRegularizationRequest Input(DateOnly? date = null,
                                                       int start = 9,
                                                       int end = 17,
                                                       Guid? session = null)
    {
        var day = date ?? Today;

        return new()
        {
            Date = day, CheckInTime = new(start, 0), CheckOutTime = new(end, 0),
            SessionId = session, ReasonType = RegularizationReasonType.ForgotToPunch, Reason = "Forgot to punch"
        };
    }

    protected async Task<RegularizationResponse> SubmitAsync(CreateRegularizationRequest? input = null)
    {
        var (response, result) = await CreateIdempotentClient()
                                     .POSTAsync<CreateMyRegularizationEndpoint, CreateRegularizationRequest,
                                         RegularizationResponse>(input ?? Input());

        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(await response.Content.ReadAsStringAsync());

        return result;
    }

    protected async Task<AttendanceSession> SeedSessionAsync(int start = 9, int end = 17)
    {
        var session = new AttendanceSession
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = Today,
            CheckIn = DateTime.SpecifyKind(Today.ToDateTime(new(start, 0)), DateTimeKind.Utc),
            CheckOut = DateTime.SpecifyKind(Today.ToDateTime(new(end, 0)), DateTimeKind.Utc),
            TotalMinutes = (end - start) * 60
        };
        await ExecuteDbContextAsync(async db =>
        {
            db.AttendanceSessions.Add(session);
            await db.SaveChangesAsync();
        });

        return session;
    }
}