using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Moq;
using Seyal.Domain.Constants;
using Seyal.Features.CoreHR.Invitations;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.Invitations;

public class GetOnboardingEmployeeCodePreviewEndpointTests(SeyalAppFixture app) : OnboardingTestBase(app)
{
    [Theory, InlineData(AppPermissions.EmployeesManage), InlineData(AppPermissions.OrganizationManage)]
    public async Task Preview_SkipsReservationsAndExistingCodes_WithoutConsumingSequence(string permission)
    {
        await RequestAsync();
        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.EmployeeCodePattern = "EMP-{YYYY}-{MM}-{SEQ:4}";
            var employee = await db.Employees.SingleAsync(e => e.Id == DefaultEmployeeId);
            employee.EmployeeCode = "emp-2026-11-0002";
            db.Invitations.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, InvitedById = DefaultUserId,
                    Email = "reserved@test.com", Token = $"reserved-{TestExecutionId}",
                    CustomEmployeeCode = "emp-2026-11-0001"
                });
            await db.SaveChangesAsync();
        });
        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-Permissions", permission));

        for (var i = 0; i < 2; i++)
        {
            var (response, preview) = await client.GETAsync<GetOnboardingEmployeeCodePreviewEndpoint,
                                          GetOnboardingEmployeeCodePreviewRequest, EmployeeCodePreview>(
                                          new()
                                              { BranchId = DefaultBranchId, JoinedAt = new(2026, 11, 15) });
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            preview.Pattern.ShouldBe("EMP-{YYYY}-{MM}-{SEQ:4}");
            preview.Example.ShouldBe("EMP-2026-11-0003");
            preview.IsReserved.ShouldBeFalse();
        }
        (await ExecuteDbContextAsync(db => db.BranchEmployeeCodeSequences.AsNoTracking().CountAsync())).ShouldBe(0);
    }

    [Theory, InlineData("missing-branch", HttpStatusCode.BadRequest),
     InlineData("unknown-branch", HttpStatusCode.NotFound), InlineData("invalid-department", HttpStatusCode.BadRequest),
     InlineData("invalid-date", HttpStatusCode.BadRequest), InlineData("no-permission", HttpStatusCode.Forbidden)]
    public async Task InvalidContext_ReturnsExpectedStatus(string scenario, HttpStatusCode expected)
    {
        var client = CreateClient();
        var req = new GetOnboardingEmployeeCodePreviewRequest { BranchId = DefaultBranchId };

        switch (scenario)
        {
            case "missing-branch":
                req.BranchId = Guid.Empty;

                break;
            case "unknown-branch":
                req.BranchId = Guid.NewGuid();

                break;
            case "invalid-department":
                req.DepartmentId = Guid.NewGuid();

                break;
            case "invalid-date":
                req.JoinedAt = default(DateOnly);

                break;
            case "no-permission":
                client.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");

                break;
        }
        var (response, _) = await client.GETAsync<GetOnboardingEmployeeCodePreviewEndpoint,
                                GetOnboardingEmployeeCodePreviewRequest, EmptyResponse>(req);
        response.StatusCode.ShouldBe(expected);
    }
}

public class GetOnboardingEmployeeCodePreviewLocalDateTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    protected override bool SeedDefaultBranchAndEmployee => false;

    [Fact]
    public async Task OmittedJoiningDate_UsesOrganizationLocalDate()
    {
        var clock = new Mock<TimeProvider>();
        clock.Setup(c => c.GetUtcNow()).Returns(new DateTimeOffset(2026, 11, 30, 22, 0, 0, TimeSpan.Zero));
        SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = clock.Object;
        await ExecuteDbContextAsync(async db =>
        {
            var organization = await db.Organizations.SingleAsync(o => o.Id == DefaultOrganizationId);
            organization.Timezone = "Asia/Kolkata";
            db.Branches.Add(
                new()
                {
                    Id = DefaultBranchId, OrganizationId = DefaultOrganizationId,
                    Name = "Lookup Branch", Code = "LOOK", IsHq = true, EmployeeCodePattern = "EMP-{YYYY}-{MM}-{SEQ:4}"
                });
            await db.SaveChangesAsync();
        });
        using var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-EmployeeId", "none"));
        var (response, preview) = await client.GETAsync<GetOnboardingEmployeeCodePreviewEndpoint,
                                      GetOnboardingEmployeeCodePreviewRequest, EmployeeCodePreview>(
                                      new() { BranchId = DefaultBranchId });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        preview.Example.ShouldBe("EMP-2026-12-0001");
    }
}