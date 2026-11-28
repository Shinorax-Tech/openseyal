using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.LeaveManagement.Transactions;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Transactions;

public class GetTransactionTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetTransaction_WithGlobalPermission_ReturnsSuccessfully()
    {
        var transactionId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var transaction = new LeaveTransaction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = DefaultEmployeeId,
                LeaveType = LeaveType.Sick,
                Type = LeaveTransactionType.Credit,
                Change = 5m,
                Note = "Single Read Setup"
            };
            db.LeaveTransactions.Add(transaction);
            await db.SaveChangesAsync();
            transactionId = transaction.Id;
        });

        var client = CreateClient();
        var request = new GetTransactionRequest { Id = transactionId };

        var (rsp, res) =
            await client.GETAsync<GetTransactionEndpoint, GetTransactionRequest, LeaveTransactionResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(transactionId);
        res.Change.ShouldBe(5m);
        res.Note.ShouldBe("Single Read Setup");
        res.LeaveType.ShouldBe(LeaveType.Sick);
    }

    [Fact]
    public async Task GetTransaction_AsSupervisorWithoutGlobalPermission_ReturnsSuccessfully()
    {
        var transactionId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            // Setup subordinate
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

            var transaction = new LeaveTransaction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = subEmp.Id,
                LeaveType = LeaveType.Earned,
                Type = LeaveTransactionType.Debit,
                Change = -2m,
                Note = "Subordinate Deduction"
            };
            db.LeaveTransactions.Add(transaction);
            await db.SaveChangesAsync();
            transactionId = transaction.Id;
        });

        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var request = new GetTransactionRequest { Id = transactionId };

        var (rsp, res) =
            await client.GETAsync<GetTransactionEndpoint, GetTransactionRequest, LeaveTransactionResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();
        res.Id.ShouldBe(transactionId);
    }

    [Fact]
    public async Task GetTransaction_UnrelatedEmployeeWithoutGlobalPermission_ReturnsNotFound()
    {
        var transactionId = Guid.Empty;

        await ExecuteDbContextAsync(async db =>
        {
            var targetUserId = Guid.NewGuid();
            db.Users.Add(
                new()
                {
                    Id = targetUserId, ClerkId = $"c_{targetUserId:N}", Email = $"t_{targetUserId:N}@test.com",
                    OrganizationId = DefaultOrganizationId
                });
            var targetEmp = new Employee
            {
                UserId = targetUserId,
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
            db.Employees.Add(targetEmp);

            var transaction = new LeaveTransaction
            {
                OrganizationId = DefaultOrganizationId,
                EmployeeId = targetEmp.Id,
                LeaveType = LeaveType.Casual,
                Type = LeaveTransactionType.Credit,
                Change = 1m
            };
            db.LeaveTransactions.Add(transaction);
            await db.SaveChangesAsync();
            transactionId = transaction.Id;
        });

        var client = CreateClient(c => c.DefaultRequestHeaders.Add("X-Test-OmitPermissions", "true"));
        var request = new GetTransactionRequest { Id = transactionId };

        var (rsp, _) = await client.GETAsync<GetTransactionEndpoint, GetTransactionRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }
}