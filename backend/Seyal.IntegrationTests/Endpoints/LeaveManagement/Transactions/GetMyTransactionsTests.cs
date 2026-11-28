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

public class GetMyTransactionsTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetMyTransactions_ReturnsPaginatedTransactionsForSelf()
    {
        var identifierNote = $"SelfTx_{Guid.NewGuid():N}";

        await ExecuteDbContextAsync(async db =>
        {
            // Add 2 transactions for the current user
            await db.LeaveTransactions.AddRangeAsync(
                new LeaveTransaction
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    LeaveType = LeaveType.Casual,
                    Type = LeaveTransactionType.Credit,
                    Change = 5m,
                    Note = identifierNote
                },
                new LeaveTransaction
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    LeaveType = LeaveType.Sick,
                    Type = LeaveTransactionType.Credit,
                    Change = 5m,
                    Note = identifierNote
                });

            // Add 1 transaction for another employee to ensure it's filtered out
            var otherUser = new User
            {
                Id = Guid.NewGuid(), ClerkId = $"c_{Guid.NewGuid():N}", Email = "other_tx@test.com",
                OrganizationId = DefaultOrganizationId
            };
            db.Users.Add(otherUser);

            var otherEmp = new Employee
            {
                UserId = otherUser.Id,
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
            db.Employees.Add(otherEmp);

            db.LeaveTransactions.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = otherEmp.Id,
                    LeaveType = LeaveType.Unpaid,
                    Type = LeaveTransactionType.Credit,
                    Change = 10m,
                    Note = identifierNote
                });

            await db.SaveChangesAsync();
        });

        var req = new GetMyTransactionsRequest { Filter = $"Note={identifierNote}" };
        var client = CreateClient();

        var (rsp, res) =
            await client
                .GETAsync<GetMyTransactionsEndpoint, GetMyTransactionsRequest, Paging<LeaveTransactionResponse>>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        res.ShouldNotBeNull();

        // Assert only the 2 transactions belonging to DefaultEmployeeId were returned
        res.Data.Count().ShouldBe(2);
        res.Data.All(t => t.Note == identifierNote).ShouldBeTrue();
        res.Data.All(t => t.EmployeeId == DefaultEmployeeId).ShouldBeTrue();
    }

    [Fact]
    public async Task GetMyTransactions_NoEmployeeClaim_ReturnsForbidden()
    {
        // Simulate a user who has an account but isn't linked as an Employee yet
        var client = CreateClient(c => { c.DefaultRequestHeaders.Add("X-Test-EmployeeId", "none"); });

        var req = new GetMyTransactionsRequest();

        var (rsp, _) =
            await client.GETAsync<GetMyTransactionsEndpoint, GetMyTransactionsRequest, EmptyResponse>(req);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }
}