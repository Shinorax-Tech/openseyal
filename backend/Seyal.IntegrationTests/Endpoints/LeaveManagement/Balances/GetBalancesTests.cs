using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Features.LeaveManagement.Balances;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Balances;

public class GetBalancesTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task BalanceCapabilities_MatchDirectReportSetDeleteAndRestore(bool manager)
    {
        LeaveBalance active = null!,
                     archived = null!,
                     other = null!;
        await ExecuteDbContextAsync(async db =>
        {
            var people = await ScopedRecordTestData.SeedAsync(db, DefaultOrganizationId, DefaultEmployeeId);
            active = new()
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = people.Report.Id, LeaveType = LeaveType.Casual,
                Balance = 10
            };
            archived = new()
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = people.Report.Id, LeaveType = LeaveType.Earned,
                Balance = 5,
                DeletedAt = DateTime.UtcNow
            };
            other = new()
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = people.Other.Id, LeaveType = LeaveType.Casual,
                Balance = 10
            };
            await db.LeaveBalances.AddRangeAsync(active, archived, other);
            await db.SaveChangesAsync();
        });
        var client = CreateClient(c => ScopedRecordTestData.Configure(
            c,
            AppPermissions.LeavesRead,
            AppPermissions.LeavesManage,
            manager));
        var (rsp, page) =
            await client.GETAsync<GetBalancesEndpoint, GetBalancesRequest, Paging<EmployeeBalanceResponse>>(
                new() { IncludeDeleted = true });
        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var editable = page.Data.Single(r => r.Id == active.Id);
        editable.CanEdit.ShouldBe(manager);
        editable.CanDelete.ShouldBe(manager);
        editable.CanRestore.ShouldBeFalse();
        var deleted = page.Data.Single(r => r.Id == archived.Id);
        deleted.CanEdit.ShouldBeFalse();
        deleted.CanDelete.ShouldBeFalse();
        deleted.CanRestore.ShouldBe(manager);
        deleted.EditDenialReason.ShouldBe(RecordActionDenialCode.RecordDeleted);
        page.Data.Single(r => r.Id == other.Id).CanEdit.ShouldBeFalse();
        var (_, detail) =
            await client.GETAsync<GetBalanceEndpoint, GetBalanceRequest, EmployeeBalanceResponse>(
                new() { Id = active.Id });
        detail.CanEdit.ShouldBe(editable.CanEdit);
        detail.CanDelete.ShouldBe(editable.CanDelete);
        var (edit, updated) = await client.POSTAsync<SetBalanceEndpoint, SetBalanceRequest, EmployeeBalanceResponse>(
                                  new()
                                  {
                                      EmployeeId = active.EmployeeId, LeaveType = active.LeaveType, Days = 2,
                                      IfMatch = ConcurrencyTokenHelper.ToHeader(editable.ConcurrencyToken)
                                  });
        edit.StatusCode.ShouldBe(manager ? HttpStatusCode.OK : HttpStatusCode.Forbidden);

        if (manager)
        {
            updated.AccruedBalance.ShouldBe(12m);
            updated.CanEdit.ShouldBeTrue();
            updated.CanDelete.ShouldBeTrue();
        }
        ScopedRecordTestData.NewKey(client);
        var (remove, _) = await client.DELETEAsync<DeleteBalanceEndpoint, DeleteBalanceRequest, EmptyResponse>(
                              new()
                              {
                                  Id = active.Id,
                                  IfMatch = ConcurrencyTokenHelper.ToHeader(
                                      manager ? updated.ConcurrencyToken : editable.ConcurrencyToken)
                              });
        remove.StatusCode.ShouldBe(manager ? HttpStatusCode.NoContent : HttpStatusCode.Forbidden);
        ScopedRecordTestData.NewKey(client);
        var (restore, restored) =
            await client.POSTAsync<RestoreBalanceEndpoint, RestoreBalanceRequest, EmployeeBalanceResponse>(
                new()
                    { Id = archived.Id, IfMatch = ConcurrencyTokenHelper.ToHeader(deleted.ConcurrencyToken) });
        restore.StatusCode.ShouldBe(manager ? HttpStatusCode.OK : HttpStatusCode.Forbidden);

        if (manager)
        {
            restored.CanEdit.ShouldBeTrue();
            restored.CanDelete.ShouldBeTrue();
            restored.CanRestore.ShouldBeFalse();
        }
    }

    [Fact]
    public async Task GetBalances_WithGlobalPermission_ReturnsPaginatedAndFiltered()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var balance1 = new LeaveBalance
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                LeaveType = LeaveType.Sick,
                Balance = 10m,
                PendingDays = 3.5m
            };
            var balance2 = new LeaveBalance
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                LeaveType = LeaveType.Casual,
                Balance = 5m
            };
            await db.LeaveBalances.AddRangeAsync(balance1, balance2);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var request = new GetBalancesRequest
        {
            Filter = "LeaveType=Sick,AccruedBalance>9,PendingDays>3"
        };

        var (rsp, res) =
            await client.GETAsync<GetBalancesEndpoint, GetBalancesRequest, Paging<EmployeeBalanceResponse>>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);

        var item = res.Data.First();
        item.LeaveType.ShouldBe(LeaveType.Sick);
        item.AccruedBalance.ShouldBe(10m);
        item.PendingDays.ShouldBe(3.5m);
        item.AvailableBalance.ShouldBe(6.5m);
    }

    [Fact]
    public async Task GetBalances_AsSupervisorWithoutGlobalPermission_FiltersToSubordinates()
    {
        var subEmpId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            // Setup subordinate explicitly inside context
            var subUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = subUserId, ClerkId = $"c_{subUserId:N}", Email = $"sub_{subUserId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            var subEmp = new Employee
            {
                UserId = subUserId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Supervisors = [new() { OrganizationId = DefaultOrganizationId, SupervisorId = DefaultEmployeeId }],
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(subEmp);

            // Setup unrelated employee
            var unrelatedUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = unrelatedUserId, ClerkId = $"c_{unrelatedUserId:N}",
                    Email = $"unrelated_{unrelatedUserId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            var unrelatedEmp = new Employee
            {
                UserId = unrelatedUserId,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(unrelatedEmp);
            await db.SaveChangesAsync();

            // Create balances for both
            var subBalance = new LeaveBalance
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = subEmp.Id, LeaveType = LeaveType.Earned,
                Balance = 12m
            };
            var unrelatedBalance = new LeaveBalance
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = unrelatedEmp.Id, LeaveType = LeaveType.Earned,
                Balance = 15m
            };
            await db.LeaveBalances.AddRangeAsync(subBalance, unrelatedBalance);
            await db.SaveChangesAsync();

            subEmpId = subEmp.Id;
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); // Drop LeavesRead global claims
        });

        var request = new GetBalancesRequest();
        var (rsp, res) =
            await client.GETAsync<GetBalancesEndpoint, GetBalancesRequest, Paging<EmployeeBalanceResponse>>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();

        // Ensure we only retrieve subordinate balances
        var match = res.Data.Where(b => b.EmployeeId == subEmpId).ToList();
        match.Count.ShouldBe(1);
        match.First().AccruedBalance.ShouldBe(12m);

        res.Data.Any(b => b.EmployeeId != subEmpId).ShouldBeFalse();
    }

    [Fact]
    public async Task GetBalances_FilterByEmployeeCode_ReturnsMatchingRecord()
    {
        var testCode = $"BAL-{Guid.NewGuid():N}"[..12].ToUpperInvariant();
        var empId = Guid.NewGuid();

        await ExecuteDbContextAsync(async db =>
        {
            var u = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = $"bal_{Guid.NewGuid():N}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(u);

            var e = new Employee
            {
                Id = empId,
                UserId = u.Id,
                OrganizationId = DefaultOrganizationId,
                Status = EmployeeStatus.Active,
                EmployeeCode = testCode,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = default, BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(e);

            var b = new LeaveBalance
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = empId, LeaveType = LeaveType.Earned, Balance = 15m
            };
            db.LeaveBalances.Add(b);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var request = new GetBalancesRequest
        {
            Filter = $"EmployeeCode={testCode}"
        };

        var (rsp, res) =
            await client.GETAsync<GetBalancesEndpoint, GetBalancesRequest, Paging<EmployeeBalanceResponse>>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);
        res.Data.First().EmployeeCode.ShouldBe(testCode);
        res.Data.First().LeaveType.ShouldBe(LeaveType.Earned);
        res.Data.First().AccruedBalance.ShouldBe(15m);
    }
}