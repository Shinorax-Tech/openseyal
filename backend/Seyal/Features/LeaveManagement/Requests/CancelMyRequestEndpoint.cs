using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Features.Common.Services;
using Seyal.Features.CoreHR.Resignations;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.LeaveManagement.Requests;

public class CancelMyRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;
}

public class CancelMyRequestEndpoint(AppDbContext dbContext,
                                     TimeProvider timeProvider,
                                     ITimezoneService tzService,
                                     ICurrentUserService currentUser,
                                     CancelMyRequestItemMapper mapper)
    : Endpoint<CancelMyRequest, MyLeaveRequestResponse>
{
    public override void Configure()
    {
        Post("requests/me/{id}/cancel");
        Group<LeaveGroup>();
        ClaimsAll("seyal_user_id", "organization_id", "employee_id");
    }

    public override async Task HandleAsync(CancelMyRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        var employeeId = currentUser.EmployeeId!.Value;

        var leaveRequest = await dbContext.LeaveRequests.AuthorizeScope(
                                              currentUser,
                                              "",
                                              true)
                                          .Include(lr => lr.Proof)
                                          .FirstOrDefaultAsync(
                                              lr => lr.Id == req.Id && lr.EmployeeId == employeeId,
                                              ct);

        if (leaveRequest == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        if (leaveRequest.Status is RequestStatus.Cancelled or RequestStatus.Rejected)
            throw new ApiException(400, "This leave request is already cancelled or rejected.");

        var branchId = await dbContext.Employees
                                      .Where(e => e.Id == employeeId)
                                      .Select(e => e.BranchId)
                                      .FirstOrDefaultAsync(ct);

        var tzInfo = await tzService.GetEffectiveTimezoneAsync(organizationId, branchId, ct);
        var nowUtc = timeProvider.GetUtcNow().UtcDateTime;
        var localNow = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, tzInfo);
        var today = DateOnly.FromDateTime(localNow);

        // Prevent self-cancelling of leaves that have already started/occurred.
        if (leaveRequest.StartDate < today)
            throw new ApiException(400, "Cannot cancel past or currently active leaves. Please contact HR.");

        dbContext.RequireVersion(leaveRequest, req.IfMatch);

        // If it's just Pending, we can just cancel it without balance refund
        if (leaveRequest.Status == RequestStatus.Pending)
        {
            mapper.CancelRequest(leaveRequest, nowUtc);

            await dbContext.SaveChangesAsync(ct);

            await new LeaveCancelledEvent
            {
                OrganizationId = leaveRequest.OrganizationId,
                BranchId = leaveRequest.BranchId,
                EmployeeId = leaveRequest.EmployeeId,
                LeaveRequestId = leaveRequest.Id,
                StartDate = leaveRequest.StartDate,
                EndDate = leaveRequest.EndDate
            }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

            await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, ToResponse(leaveRequest)), ct);

            return;
        }

        // If it was already Approved, we need a DB Transaction to refund the balance
        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

        try
        {
            await LeaveExitCancellation.ApplyAsync(dbContext, leaveRequest, nowUtc, ct);

            await dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);

            await new LeaveCancelledEvent
            {
                OrganizationId = leaveRequest.OrganizationId,
                BranchId = leaveRequest.BranchId,
                EmployeeId = leaveRequest.EmployeeId,
                LeaveRequestId = leaveRequest.Id,
                StartDate = leaveRequest.StartDate,
                EndDate = leaveRequest.EndDate
            }.PublishAsync(Mode.WaitForNone, CancellationToken.None);

            await Send.OkAsync(await ApprovalResponseQueries.EnrichAsync(HttpContext, ToResponse(leaveRequest)), ct);
        }
        catch (Exception)
        {
            await transaction.RollbackAsync(ct);

            throw;
        }
    }

    private static MyLeaveRequestResponse ToResponse(LeaveRequest leaveRequest)
        => new()
        {
            Id = leaveRequest.Id,
            StartDate = leaveRequest.StartDate,
            EndDate = leaveRequest.EndDate,
            TotalDays = leaveRequest.TotalDays,
            Reason = leaveRequest.Reason,
            Status = leaveRequest.Status,
            RejectedReason = leaveRequest.RejectedReason,
            Type = leaveRequest.Type,
            ProofId = leaveRequest.ProofId,
            ProofFileName = leaveRequest.Proof?.Name,
            CreatedAt = leaveRequest.CreatedAt,
            ApprovedAt = leaveRequest.ApprovedAt,
            RejectedAt = leaveRequest.RejectedAt,
            ConcurrencyToken = leaveRequest.xmin.ToString()
        };
}

public sealed class CancelMyRequestItemMapper : Mapper<LeaveRequest, object, LeaveTransaction>
{
    public LeaveTransaction ToEntity(LeaveRequest r, Guid organizationId, Guid employeeId)
        => new()
        {
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            LeaveType = r.Type,
            Type = LeaveTransactionType.Reversal,
            Change = r.TotalDays, // Positive for refund
            ReferenceId = r.Id,
            Note = "Employee cancelled approved future leave"
        };

    public LeaveBalance ToBalance(LeaveRequest r, Guid organizationId, Guid employeeId)
        => new()
        {
            OrganizationId = organizationId,
            EmployeeId = employeeId,
            LeaveType = r.Type,
            Balance = r.TotalDays
        };

    public void CancelRequest(LeaveRequest r, DateTime cancelledAt)
    {
        r.Status = RequestStatus.Cancelled;
        r.CancelledAt = cancelledAt;
    }

    public void RefundBalance(LeaveBalance balance, LeaveRequest r)
    {
        balance.Balance += r.TotalDays;
    }
}