using System.Net;
using FastEndpoints;
using Gridify;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.LeaveManagement.Transactions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Transactions;

public class GetTransactionsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetTransactions_WithGlobalPermission_ReturnsPagingAndProjection()
    {
        await ExecuteDbContextAsync(async db =>
        {
            var transaction1 = new LeaveTransaction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                LeaveType = LeaveType.Sick,
                Type = LeaveTransactionType.Credit,
                Change = 10m,
                Note = "Sustained Sick Allocation"
            };
            var transaction2 = new LeaveTransaction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                LeaveType = LeaveType.Casual,
                Type = LeaveTransactionType.Debit,
                Change = -2m,
                Note = "Casual deduction"
            };
            await db.LeaveTransactions.AddRangeAsync(transaction1, transaction2);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();
        var request = new GetTransactionsRequest
        {
            Filter = "LeaveType=Sick"
        };

        var (rsp, res) =
            await client
                .GETAsync<GetTransactionsEndpoint, GetTransactionsRequest, Paging<LeaveTransactionResponse>>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Data.Count().ShouldBe(1);

        var item = res.Data.First();
        item.LeaveType.ShouldBe(LeaveType.Sick);
        item.Change.ShouldBe(10m);
        item.Note.ShouldBe("Sustained Sick Allocation");
    }

    [Fact]
    public async Task GetTransactions_AsSupervisorWithoutGlobalPermission_FiltersToSubordinates()
    {
        var subEmpId = Guid.Empty;
        var unrelatedEmpId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            // Setup subordinate
            var subUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = subUserId,
                    ClerkId = $"c_{subUserId:N}",
                    Email = $"sub_{subUserId:N}@test.com",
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
                    Id = unrelatedUserId,
                    ClerkId = $"c_{unrelatedUserId:N}",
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

            var subTx = new LeaveTransaction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = subEmp.Id,
                LeaveType = LeaveType.Casual,
                Type = LeaveTransactionType.Credit,
                Change = 5m,
                Note = "Subordinate transaction"
            };
            var unrelatedTx = new LeaveTransaction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = unrelatedEmp.Id,
                LeaveType = LeaveType.Casual,
                Type = LeaveTransactionType.Credit,
                Change = 5m,
                Note = "Unrelated transaction"
            };
            await db.LeaveTransactions.AddRangeAsync(subTx, unrelatedTx);
            await db.SaveChangesAsync();

            subEmpId = subEmp.Id;
            unrelatedEmpId = unrelatedEmp.Id;
        });

        var client = CreateClient(c =>
        {
            c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"); // Remove global read perms
        });

        var request = new GetTransactionsRequest();
        var (rsp, res) =
            await client
                .GETAsync<GetTransactionsEndpoint, GetTransactionsRequest, Paging<LeaveTransactionResponse>>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();

        // Should only retrieve subordinate transactions
        var match = res.Data.Where(t => t.EmployeeId == subEmpId).ToList();
        match.Count.ShouldBe(1);
        match.First().Note.ShouldBe("Subordinate transaction");

        res.Data.Any(t => t.EmployeeId == unrelatedEmpId).ShouldBeFalse();
    }

    [Fact]
    public async Task GetTransactions_IncludeDeleted_RespectsFlag()
    {
        var uniqueNote = $"Deleted transaction {Guid.NewGuid():N}";
        await ExecuteDbContextAsync(async db =>
        {
            var deletedTx = new LeaveTransaction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                LeaveType = LeaveType.Earned,
                Type = LeaveTransactionType.Credit,
                Change = 10m,
                Note = uniqueNote,
                DeletedAt = DateTime.UtcNow // Soft deleted
            };
            db.LeaveTransactions.Add(deletedTx);
            await db.SaveChangesAsync();
        });

        var client = CreateClient();

        // Without IncludeDeleted
        var reqActive = new GetTransactionsRequest { IncludeDeleted = false, Filter = $"Note={uniqueNote}" };
        var (rspActive, resActive) =
            await client.GETAsync<GetTransactionsEndpoint, GetTransactionsRequest, Paging<LeaveTransactionResponse>>(
                reqActive);

        rspActive.StatusCode.ShouldBe(HttpStatusCode.OK);
        resActive.ShouldNotBeNull();
        resActive.Data.ShouldBeEmpty();

        // Add Filter to scope down results securely since IgnoreQueryFilters() drops organization walls
        var reqDeleted = new GetTransactionsRequest { IncludeDeleted = true, Filter = $"Note={uniqueNote}" };
        var (rspDeleted, resDeleted) =
            await client.GETAsync<GetTransactionsEndpoint, GetTransactionsRequest, Paging<LeaveTransactionResponse>>(
                reqDeleted);

        rspDeleted.StatusCode.ShouldBe(HttpStatusCode.OK);
        resDeleted.ShouldNotBeNull();
        resDeleted.Data.Count().ShouldBe(1);
        resDeleted.Data.First().Note.ShouldBe(uniqueNote);
    }
}