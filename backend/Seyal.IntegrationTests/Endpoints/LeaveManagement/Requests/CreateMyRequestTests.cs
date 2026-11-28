using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Features.LeaveManagement;
using Seyal.Features.LeaveManagement.Requests;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Requests;

public class CreateMyRequestTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private static (DateOnly Friday, DateOnly Saturday, DateOnly Sunday, DateOnly Monday, DateOnly Tuesday)
        GetDeterministicDates()
    {
        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var friday = today;
        while (friday.DayOfWeek != DayOfWeek.Friday)
            friday = friday.AddDays(1);

        if (friday == today)
            friday = friday.AddDays(7);

        return (
                   friday,
                   friday.AddDays(1), // Saturday
                   friday.AddDays(2), // Sunday
                   friday.AddDays(3), // Monday
                   friday.AddDays(4)  // Tuesday
               );
    }

    [Fact]
    public async Task FutureHirePaidLeaveCanBeApprovedBeforeJoining()
    {
        var (joinedAt, _, _, _, _) = GetDeterministicDates();
        await ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.Include(e => e.Assignments)
                                   .SingleAsync(e => e.Id == DefaultEmployeeId);
            employee.JoinedAt = joinedAt;
            employee.Assignments.Single().EffectiveFrom = joinedAt;
            db.LeaveBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    LeaveType = LeaveType.Earned, Balance = 5
                });
            await db.SaveChangesAsync();
        });
        var (submitted, request) = await CreateIdempotentClient()
                                       .POSTAsync<CreateMyRequestEndpoint, CreateMyRequest, MyLeaveRequestResponse>(
                                           new()
                                           {
                                               StartDate = joinedAt, EndDate = joinedAt, Type = LeaveType.Earned,
                                               Reason = "Advance paid leave"
                                           });
        submitted.StatusCode.ShouldBe(HttpStatusCode.Created);
        var token = await GetApprovalStepTokenAsync(request.Id);
        var client = await CreateApproverClientAsync(token);
        var (approved, _) =
            await client.ReviewAsync<EmployeeLeaveRequestResponse>(
                this,
                ApprovalRequestType.Leave,
                ApprovalDecision.Approve,
                false,
                new() { Id = request.Id });
        approved.StatusCode.ShouldBe(HttpStatusCode.OK);
        await ExecuteDbContextAsync(async db =>
        {
            var ledger = await db.LeaveTransactions.AsNoTracking()
                                 .SingleAsync(t => t.ReferenceId == request.Id);
            ledger.BranchId.ShouldBe(DefaultBranchId);
            ledger.Change.ShouldBe(-1);
            var balance = await db.LeaveBalances.AsNoTracking().SingleAsync(b => b.EmployeeId == DefaultEmployeeId);
            balance.Balance.ShouldBe(4);
            balance.PendingDays.ShouldBe(0);
        });
    }

    [Fact]
    public async Task FutureHireCanSubmitUnpaidLeaveOnJoiningDate()
    {
        var (joinedAt, _, _, _, _) = GetDeterministicDates();
        await ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.Include(e => e.Assignments)
                                   .SingleAsync(e => e.Id == DefaultEmployeeId);
            employee.JoinedAt = joinedAt;
            employee.Assignments.Single().EffectiveFrom = joinedAt;
            await db.SaveChangesAsync();
        });
        var (response, result) = await CreateIdempotentClient()
                                     .POSTAsync<CreateMyRequestEndpoint, CreateMyRequest, MyLeaveRequestResponse>(
                                         new()
                                         {
                                             StartDate = joinedAt, EndDate = joinedAt, Type = LeaveType.Unpaid,
                                             Reason = "Advance request"
                                         });
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var request = await FindEntityAsync<LeaveRequest>(result.Id);
        request.ShouldNotBeNull();
        request.BranchId.ShouldBe(DefaultBranchId);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task CreateLeaveRequest_Unpaid_ReturnsFullResourceAndCalculatedDays(bool autoApprove)
    {
        var (friday, _, sunday, _, _) = GetDeterministicDates();
        var proofId = Guid.NewGuid();
        await ExecuteDbContextAsync(async db =>
        {
            if (autoApprove)
            {
                db.ApprovalConfigurations.RemoveRange(
                    await db.ApprovalConfigurations.Where(c => c.RequestType == ApprovalRequestType.Leave)
                            .ToListAsync());
            }
            db.Files.Add(
                new()
                {
                    Id = proofId, OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    UploadedById = DefaultEmployeeId, Name = "leave-proof.pdf", ContentType = "application/pdf",
                    Purpose = FilePurpose.LeaveProof
                });
            await db.SaveChangesAsync();
        });
        var request = new CreateMyRequest
        {
            StartDate = friday,
            EndDate = sunday,
            Type = LeaveType.Unpaid,
            Reason = "Deterministic Weekend Span",
            ProofId = proofId,
            IsHalfDay = false
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.POSTAsync<CreateMyRequestEndpoint, CreateMyRequest, MyLeaveRequestResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.TotalDays.ShouldBe(1.0m);

        res.StartDate.ShouldBe(request.StartDate);
        res.EndDate.ShouldBe(request.EndDate);
        res.Type.ShouldBe(request.Type);
        res.Reason.ShouldBe(request.Reason);
        res.Status.ShouldBe(autoApprove ? RequestStatus.Approved : RequestStatus.Pending);
        res.ProofId.ShouldBe(proofId);
        res.ProofFileName.ShouldBe("leave-proof.pdf");
        res.CreatedAt.ShouldNotBe(default);
        res.RejectedAt.ShouldBeNull();
        res.ApprovalRounds.Count.ShouldBe(1);
        res.ApprovalRounds[0].Status.ShouldBe(autoApprove ? ApprovalRoundStatus.Approved : ApprovalRoundStatus.Pending);

        if (autoApprove)
        {
            res.ApprovedAt.ShouldNotBeNull();
            res.ApprovalSteps.ShouldBeEmpty();
        }
        else
        {
            res.ApprovedAt.ShouldBeNull();
            res.ApprovalSteps.ShouldNotBeEmpty();
        }
        rsp.Headers.ETag.ShouldNotBeNull();
        rsp.Headers.ETag.Tag.ShouldBe($"\"{res.ConcurrencyToken}\"");
        rsp.Headers.Location.ShouldNotBeNull();
        rsp.Headers.Location.ToString().ShouldEndWith($"/requests/me/{res.Id}");

        var (getRsp, _) = await CreateClient()
                              .GETAsync<GetMyRequestEndpoint, GetMyRequestRequest, MyLeaveRequestResponse>(
                                  new() { Id = res.Id });
        getRsp.StatusCode.ShouldBe(HttpStatusCode.OK);
        var createdBody = await rsp.Content.ReadAsStringAsync();
        createdBody.ShouldBe(await getRsp.Content.ReadAsStringAsync());
        createdBody.ShouldNotContain("systemCalculatedDays");
        createdBody.ShouldNotContain("message");

        var (replayRsp, replay) = await client
                                      .POSTAsync<CreateMyRequestEndpoint, CreateMyRequest, MyLeaveRequestResponse>(
                                          request);
        replayRsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        replay.Id.ShouldBe(res.Id);
        (await replayRsp.Content.ReadAsStringAsync()).ShouldBe(createdBody);

        var leaveRequest = await FindEntityAsync<LeaveRequest>(res.Id);
        leaveRequest.ShouldNotBeNull();
        leaveRequest.TotalDays.ShouldBe(res.TotalDays);
        leaveRequest.CreatedAt.ShouldBe(res.CreatedAt);
        leaveRequest.ApprovedAt.ShouldBe(res.ApprovedAt);
    }

    [Fact]
    public async Task CreateLeaveRequest_Paid_WithInsufficientBalance_ReturnsBadRequest()
    {
        var (_, _, _, monday, _) = GetDeterministicDates();
        var request = new CreateMyRequest
        {
            StartDate = monday,
            EndDate = monday,
            Type = LeaveType.Earned,
            Reason = "Insufficient Balance Test"
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<CreateMyRequestEndpoint, CreateMyRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("Insufficient");
    }

    [Fact]
    public async Task CreateLeaveRequest_Paid_WithInsufficientBalanceConsideringPendingRequests_ReturnsBadRequest()
    {
        var (_, _, _, monday, tuesday) = GetDeterministicDates();
        await ExecuteDbContextAsync(async db =>
        {
            db.LeaveBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    LeaveType = LeaveType.Casual,
                    Balance = 3m // Total balance 3 days
                });

            // Pending request for 2 days
            db.LeaveRequests.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    StartDate = monday,
                    EndDate = monday,
                    TotalDays = 2m,
                    Type = LeaveType.Casual,
                    Status = RequestStatus.Pending,
                    Reason = "Existing pending request"
                });
            await db.SaveChangesAsync();
        });

        // Request 2 days (Tuesday & Wednesday: 2.0 days) when effective available balance is 1.0 day
        var request = new CreateMyRequest
        {
            StartDate = tuesday,
            EndDate = tuesday.AddDays(1),
            Type = LeaveType.Casual,
            Reason = "Exceeds effective available balance"
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<CreateMyRequestEndpoint, CreateMyRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("considering your pending requests");
    }

    [Fact]
    public async Task CreateLeaveRequest_DuplicateName_ReturnsConflict()
    {
        var (friday, _, _, _, _) = GetDeterministicDates();
        await ExecuteDbContextAsync(async db =>
        {
            db.LeaveRequests.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    StartDate = friday,
                    EndDate = friday,
                    TotalDays = 1.0m,
                    Status = RequestStatus.Pending,
                    Reason = "Already requested"
                });
            await db.SaveChangesAsync();
        });

        var request = new CreateMyRequest
        {
            StartDate = friday,
            EndDate = friday,
            Type = LeaveType.Unpaid,
            Reason = "Overlapping request attempt"
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<CreateMyRequestEndpoint, CreateMyRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("You already have a pending or approved leave request during this period");
    }

    [Fact]
    public async Task CreateLeaveRequest_Paid_WithSufficientBalance_Succeeds()
    {
        var (_, _, _, monday, _) = GetDeterministicDates();
        await ExecuteDbContextAsync(async db =>
        {
            db.LeaveBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId,
                    EmployeeId = DefaultEmployeeId,
                    LeaveType = LeaveType.Earned,
                    Balance = 5m
                });
            await db.SaveChangesAsync();
        });

        var request = new CreateMyRequest
        {
            StartDate = monday,
            EndDate = monday,
            Type = LeaveType.Earned,
            Reason = "Vacation with sufficient balance"
        };

        var client = CreateIdempotentClient();

        var (rsp, res) =
            await client.POSTAsync<CreateMyRequestEndpoint, CreateMyRequest, MyLeaveRequestResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.Created);
        res.ShouldNotBeNull();
        res.Id.ShouldNotBe(Guid.Empty);
        res.TotalDays.ShouldBe(1.0m);
    }

    [Fact]
    public async Task CreateLeaveRequest_OptionalHoliday_WithoutMatchingHoliday_ReturnsBadRequest()
    {
        var (_, _, _, monday, _) = GetDeterministicDates();
        var request = new CreateMyRequest
        {
            StartDate = monday,
            EndDate = monday,
            Type = LeaveType.OptionalHoliday,
            Reason = "Unseeded Holiday"
        };

        var client = CreateIdempotentClient();

        var (rsp, _) = await client.POSTAsync<CreateMyRequestEndpoint, CreateMyRequest, EmptyResponse>(request);

        rsp.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var content = await rsp.Content.ReadAsStringAsync();
        content.ShouldContain("no Optional Public Holiday is defined for this date");
    }

    [Fact]
    public async Task CreateLeaveRequest_TimedHalfDay_PersistsUtcBoundaries()
    {
        var date = new DateOnly(2026, 1, 22);
        await ExecuteDbContextAsync(async db =>
        {
            var branch = await db.Branches.SingleAsync(b => b.Id == DefaultBranchId);
            branch.Timezone = "UTC";
            await db.SaveChangesAsync();
        });
        var start = new DateTime(2026, 1, 22, 9, 0, 0, DateTimeKind.Utc);
        var (http, result) = await CreateIdempotentClient()
                                 .POSTAsync<CreateMyRequestEndpoint, CreateMyRequest, MyLeaveRequestResponse>(
                                     new()
                                     {
                                         StartDate = date, EndDate = date, Type = LeaveType.Unpaid,
                                         Reason = "Timed absence",
                                         IsHalfDay = true, PartialStartAt = start, PartialEndAt = start.AddHours(4)
                                     });
        http.StatusCode.ShouldBe(HttpStatusCode.Created);
        result.TotalDays.ShouldBe(.5m);
        result.PartialStartAt.ShouldBe(start);
        result.PartialEndAt.ShouldBe(start.AddHours(4));
        var entity = await FindEntityAsync<LeaveRequest>(result.Id);
        entity!.PartialStartAt.ShouldBe(start);
        entity.PartialEndAt.ShouldBe(start.AddHours(4));
        var (_, read) = await CreateClient().GETAsync<GetMyRequestEndpoint, GetMyRequestRequest,
                            MyLeaveRequestResponse>(new() { Id = result.Id });
        read.PartialStartAt.ShouldBe(start);
        read.PartialEndAt.ShouldBe(start.AddHours(4));
    }
}