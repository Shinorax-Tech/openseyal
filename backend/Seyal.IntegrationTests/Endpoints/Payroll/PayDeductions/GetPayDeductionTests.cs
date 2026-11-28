using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Payroll.PayDeductions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.PayDeductions;

public class GetPayDeductionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetPayDeduction_DeletedRecord_RequiresOptIn()
    {
        var id = await ExecuteDbContextAsync(async db =>
        {
            var deduction = new PayDeduction
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                Date = DateOnly.FromDateTime(DateTime.UtcNow), DeletedAt = DateTime.UtcNow
            };
            db.PayDeductions.Add(deduction);
            await db.SaveChangesAsync();

            return deduction.Id;
        });

        var client = CreateClient();
        var (hidden, _) =
            await client.GETAsync<GetPayDeductionEndpoint, GetPayDeductionRequest, EmptyResponse>(new() { Id = id });
        hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);

        var (visible, deduction) = await client
                                       .GETAsync<GetPayDeductionEndpoint, GetPayDeductionRequest, PayDeductionResponse>(
                                           new() { Id = id, IncludeDeleted = true });
        visible.StatusCode.ShouldBe(HttpStatusCode.OK);
        deduction.Id.ShouldBe(id);
        deduction.DeletedAt.ShouldNotBeNull();
        visible.Headers.ETag?.Tag.ShouldBe($"\"{deduction.ConcurrencyToken}\"");
    }

    [Fact]
    public async Task GetPayDeduction_WithGlobalPermissions_Succeeds()
    {
        var deductionId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var deduction = new PayDeduction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(30)),
                Days = 1.0m,
                Reason = "Sick"
            };
            db.PayDeductions.Add(deduction);
            await db.SaveChangesAsync();
            deductionId = deduction.Id;
        });

        var req = new GetPayDeductionRequest { Id = deductionId };
        var client = CreateClient();

        var (rsp, res) =
            await client.GETAsync<GetPayDeductionEndpoint, GetPayDeductionRequest, PayDeductionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        rsp.Headers.ETag.ShouldNotBeNull();
        rsp.Headers.ETag.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        res.Id.ShouldBe(deductionId);
        res.EmployeeId.ShouldBe(DefaultEmployeeId);
        res.Days.ShouldBe(1.0m);
        res.Reason.ShouldBe("Sick");
    }

    [Fact]
    public async Task GetPayDeduction_SelfView_WithoutGlobalPermissions_Succeeds()
    {
        var deductionId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var deduction = new PayDeduction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(31)),
                Days = 0.5m,
                Reason = "Self View Test"
            };
            db.PayDeductions.Add(deduction);
            await db.SaveChangesAsync();
            deductionId = deduction.Id;
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-UserId", DefaultUserId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OrganizationId", DefaultOrganizationId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-EmployeeId", DefaultEmployeeId.ToString());
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true");
        });

        var req = new GetPayDeductionRequest { Id = deductionId };
        var (rsp, res) =
            await client.GETAsync<GetPayDeductionEndpoint, GetPayDeductionRequest, PayDeductionResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        rsp.Headers.ETag.ShouldNotBeNull();
        rsp.Headers.ETag.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        res.Id.ShouldBe(deductionId);
    }

    [Fact]
    public async Task GetPayDeduction_OtherEmployeeView_WithoutGlobalPermissions_ReturnsNotFound()
    {
        var deductionId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var organizationId = DefaultOrganizationId; // Explicitly within the same organization context
            var targetUserId = Guid.NewGuid();
            var targetUser = new User
            {
                Id = targetUserId, ClerkId = $"c_{targetUserId:N}", Email = $"tgt_{targetUserId:N}@test.com",
                OrganizationId = organizationId
            };
            db.Users.Add(targetUser);

            var targetEmp = new Employee
            {
                UserId = targetUserId,
                OrganizationId = organizationId,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = organizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(targetEmp);

            var deduction = new PayDeduction
            {
                OrganizationId = organizationId,
                EmployeeId = targetEmp.Id,
                Date = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(32)),
                Days = 1.0m,
                Reason = "Target Test"
            };
            db.PayDeductions.Add(deduction);
            await db.SaveChangesAsync();
            deductionId = deduction.Id;
        });

        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); });

        var req = new GetPayDeductionRequest { Id = deductionId };
        var (rsp, _) = await client.GETAsync<GetPayDeductionEndpoint, GetPayDeductionRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}