using System.Net;
using System.Text.Json;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Attendance.Shifts;
using Seyal.Features.Common;
using Seyal.Features.CoreHR.Departments;
using Seyal.Features.CoreHR.Designations;
using Seyal.Features.LeaveManagement.Balances;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.Features.Payroll.PayDeductions;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.BranchScoping;

public class MutationEdgeScopeTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private HttpClient Scoped(string permission, Guid branch, Guid? department = null)
        => CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("Idempotency-Key", Guid.NewGuid().ToString());
            c.DefaultRequestHeaders.Add("X-Test-Permissions", permission);
            c.DefaultRequestHeaders.Add(
                "X-Test-PermissionScopes",
                JsonSerializer.Serialize(
                    new[]
                    {
                        new PermissionScopeClaim(
                            permission,
                            false,
                            department.HasValue ? [] : [branch],
                            department.HasValue ? [department.Value] : [])
                    }));
        });

    [Theory, InlineData(false), InlineData(true)]
    public async Task LeavePolicy_CreateRejectsUnauthorizedBranchOrOrganizationDefault(bool organizationDefault)
    {
        var client = Scoped(AppPermissions.LeavesManage, Guid.NewGuid());
        var (response, _) = await client.POSTAsync<CreateLeavePolicyEndpoint, CreateLeavePolicyRequest, EmptyResponse>(
                                new()
                                {
                                    BranchId = organizationDefault ? null : DefaultBranchId,
                                    Type = LeavePolicyType.Casual
                                });
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ExecuteDbContextAsync(db => db.LeavePolicies.CountAsync())).ShouldBe(0);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Shift_MoveRequiresOriginalAndDestinationAuthority(bool sourceAllowed)
    {
        var shift = new Shift { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Existing" };
        var target = new Branch { OrganizationId = DefaultOrganizationId, Name = "Destination", Code = "DST" };
        await ExecuteDbContextAsync(async db =>
        {
            db.Branches.Add(target);
            db.Shifts.Add(shift);
            await db.SaveChangesAsync();
        });
        var client = Scoped(AppPermissions.AttendanceManage, sourceAllowed ? DefaultBranchId : target.Id);
        var (response, _) = await client.PATCHAsync<UpdateShiftEndpoint, UpdateShiftRequest, EmptyResponse>(
                                new()
                                {
                                    Id = shift.Id, IfMatch = ConcurrencyTokenHelper.ToHeader(shift.xmin.ToString()),
                                    BranchId = target.Id, Name = "Moved",
                                    StartTime = new(9, 0), EndTime = new(17, 0)
                                });
        response.StatusCode.ShouldBe(sourceAllowed ? HttpStatusCode.Forbidden : HttpStatusCode.NotFound);
        (await FindEntityAsync<Shift>(shift.Id))!.BranchId.ShouldBe(DefaultBranchId);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Department_CreateRequiresBranchAuthority(bool authorized)
    {
        var client = Scoped(AppPermissions.DepartmentsManage, authorized ? DefaultBranchId : Guid.NewGuid());
        var (response, _) =
            await client.POSTAsync<CreateDepartmentEndpoint, CreateDepartmentRequest, EmptyResponse>(
                new() { BranchId = DefaultBranchId, Name = "Department" });
        response.StatusCode.ShouldBe(authorized ? HttpStatusCode.Created : HttpStatusCode.Forbidden);
        (await ExecuteDbContextAsync(db => db.Departments.CountAsync(d => d.Name == "Department")))
            .ShouldBe(authorized ? 1 : 0);
    }

    [Theory, InlineData(true), InlineData(false)]
    public async Task Designation_DepartmentGrantAllowsOnlyItsOwnDepartment(bool authorized)
    {
        var allowed = new Department
            { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Allowed" };
        var denied = new Department
            { OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Name = "Denied" };
        await ExecuteDbContextAsync(async db =>
        {
            db.Departments.AddRange(allowed, denied);
            await db.SaveChangesAsync();
        });
        var client = Scoped(AppPermissions.DesignationsManage, DefaultBranchId, allowed.Id);
        var (response, _) =
            await client.POSTAsync<CreateDesignationEndpoint, CreateDesignationRequest, EmptyResponse>(
                new() { DepartmentId = authorized ? allowed.Id : denied.Id, Title = "Designation" });
        response.StatusCode.ShouldBe(authorized ? HttpStatusCode.Created : HttpStatusCode.Forbidden);
        (await ExecuteDbContextAsync(db => db.Designations.CountAsync(d => d.DepartmentId == denied.Id))).ShouldBe(0);
        (await ExecuteDbContextAsync(db => db.Designations.CountAsync(d => d.DepartmentId == allowed.Id)))
            .ShouldBe(authorized ? 1 : 0);
    }

    [Fact]
    public async Task PayDeduction_ChecksAttributionAssignmentBeforeCreatingRecord()
    {
        var client = Scoped(AppPermissions.PayDeductionsManage, Guid.NewGuid());
        var (response, _) =
            await client.POSTAsync<CreatePayDeductionEndpoint, CreatePayDeductionRequest, EmptyResponse>(
                new()
                {
                    EmployeeId = DefaultEmployeeId, Date = new(2025, 1, 1), Days = 1, Reason = "Manual deduction"
                });
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await ExecuteDbContextAsync(db => db.PayDeductions.CountAsync())).ShouldBe(0);
    }

    [Fact]
    public async Task LeaveBalance_CreateChecksEmployeeScopeBeforeLedgerPreparation()
    {
        var client = Scoped(AppPermissions.LeavesManage, Guid.NewGuid());
        var (response, _) = await client.POSTAsync<SetBalanceEndpoint, SetBalanceRequest, EmptyResponse>(
                                new()
                                {
                                    EmployeeId = DefaultEmployeeId, Days = 1
                                });
        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await ExecuteDbContextAsync(db => db.LeaveBalances.CountAsync())).ShouldBe(0);
        (await ExecuteDbContextAsync(db => db.LeaveTransactions.CountAsync())).ShouldBe(0);
    }
}