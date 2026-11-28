using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Approvals;
using Seyal.Features.Attendance.Regularizations;
using Seyal.Features.Attendance.Wfh;
using Seyal.Features.Common;
using Seyal.Features.Common.Services;
using Seyal.Features.CoreHR.Resignations;
using Seyal.Features.Notifications.Events;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Domain.Services.Approvals;

public sealed class ApprovalWorkflow(AppDbContext db,
                                     ICurrentUserService user,
                                     TimeProvider clock,
                                     ITimezoneService timezone,
                                     IAttendanceTimesheetSyncService timesheetSync)
{
    public async Task SubmitAsync(IApprovalRequest request,
                                  CancellationToken ct,
                                  bool required = true,
                                  ApprovalPurpose purpose = ApprovalPurpose.Submission)
    {
        if (db.Database.CurrentTransaction == null)
            throw new InvalidOperationException("Submission requires a transaction.");

        if (request.OrganizationId != user.OrganizationId || request.EmployeeId != user.EmployeeId)
            throw new ApiException(403, "Only the employee may submit their own approval request.");

        await BranchOwnershipPreparation.PrepareAsync(db, clock, ct);
        var round = await new ApprovalExecutionEngine(db).MaterializeAsync(
                        request,
                        ct,
                        purpose,
                        required);

        if (request is LeaveRequest leave && leave.Type != LeaveType.Unpaid && purpose == ApprovalPurpose.Submission)
        {
            var balance =
                await db.LeaveBalances.SingleOrDefaultAsync(
                    b => b.EmployeeId == leave.EmployeeId && b.LeaveType == leave.Type,
                    ct) ??
                throw new ApiException(409, "A leave balance is required.");

            if (balance.Balance - balance.PendingDays < leave.TotalDays)
                throw new ApiException(409, "Insufficient available leave balance.");

            await StatutoryLeaveAllocations.ReserveAsync(db, leave, balance, ct);
            balance.PendingDays += leave.TotalDays;
        }

        if (request is ReimbursementClaim claim)
            await ReimbursementReservations.ReserveAsync(db, claim, ct);

        if (round.Steps.Count == 0)
        {
            round.Status = ApprovalRoundStatus.Approved;
            round.CompletedAt = clock.GetUtcNow().UtcDateTime;

            if (request is not WfhRequest { Status: RequestStatus.Approved })
            {
                await FinalizeAsync(
                    request,
                    round,
                    true,
                    null,
                    ct);
            }
        }
    }

    public async Task<IApprovalRequest> DecideAsync(ApprovalDecisionCommand command, CancellationToken ct)
    {
        if (!Enum.IsDefined(command.Decision))
            throw new ApiException(400, "A valid decision is required.");

        var target = await db.ApprovalRounds.AsNoTracking()
                             .Where(r => r.Id == command.ApprovalId)
                             .Select(r => new
                                 { r.RequestType, r.TargetRequestId, r.Purpose })
                             .SingleOrDefaultAsync(ct) ??
                     throw new ApiException(404, "Approval not found.");

        // Resolve scoped ownership before exposing feature entitlement or state information.
        if (command.Override &&
            (!user.GetScope(AppPermissions.ApprovalsOverride).HasAny ||
             !user.GetScope(ApprovalExecutionEngine.Permission(target.RequestType)).HasAny))
            throw new ApiException(403, "Override requires both override and workflow authority.");

        var employeeId = await EmployeeIdAsync(target.RequestType, target.TargetRequestId, ct, command.Override);
        var terms = command.Terms;

        if (terms != null &&
            ((command.Decision == ApprovalDecision.Reject &&
              (terms.ApprovedAmount.HasValue ||
               terms.ApprovedLastWorkingDay.HasValue ||
               terms.WaiveNoticeShortfall.HasValue)) ||
             (terms.ApprovedAmount.HasValue && target.RequestType != ApprovalRequestType.ReimbursementClaim) ||
             ((terms.ApprovedLastWorkingDay.HasValue || terms.WaiveNoticeShortfall.HasValue) &&
              (target.RequestType != ApprovalRequestType.Resignation || target.Purpose != ApprovalPurpose.Submission))))
            throw new ApiException(400, "Approval terms are not applicable to this decision.");

        if (command.Override && string.IsNullOrWhiteSpace(command.Reason))
            throw new ApiException(400, "An override reason is required.");

        var type = target.RequestType;
        var id = target.TargetRequestId;
        var token = command.IfMatch;
        var approve = command.Decision == ApprovalDecision.Approve;
        var reason = command.Reason;
        var amount = terms?.ApprovedAmount;
        var exit = terms?.ApprovedLastWorkingDay;
        var waive = terms?.WaiveNoticeShortfall;
        var overrideDecision = command.Override;

        if (id == Guid.Empty || !ConcurrencyTokenHelper.TryParseHeader(token, out var expectedVersion))
            throw new ApiException(400, "A nonempty Id and valid If-Match token are required.");

        if ((!approve && string.IsNullOrWhiteSpace(reason)) || reason?.Length > 2000)
        {
            throw new ApiException(
                400,
                "A rejection reason is required; comments cannot exceed 2000 characters.");
        }

        if (overrideDecision &&
            employeeId == user.EmployeeId &&
            !user.GetScope(ApprovalExecutionEngine.Permission(type)).IsGlobal)
            throw new ApiException(403, "Self-review requires global workflow approval authority.");

        await using var transaction =
            db.Database.CurrentTransaction == null ? await db.Database.BeginTransactionAsync(ct) : null;
        await db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM \"Employees\" WHERE \"OrganizationId\" = {user.OrganizationId!.Value} AND \"Id\" = {employeeId} FOR UPDATE",
            ct);
        await LockRequestAsync(type, id, ct);
        var request = await LoadAsync(type, id, ct);

        var activeRound = request.ApprovalRounds.SingleOrDefault(r => r.IsCurrent);

        if (activeRound?.Id != command.ApprovalId || activeRound.Status != ApprovalRoundStatus.Pending)
            throw new ApiException(409, "The approval round is completed or superseded.");

        waive ??= activeRound is { TermsFixed: true, WaiveNoticeShortfall: true };

        if (overrideDecision && ((BaseEntity)request).xmin != expectedVersion)
            throw new ApiException(412, "The request changed concurrently.");

        if (request is ReimbursementClaim claim && approve)
        {
            var currentRound = request.ApprovalRounds.SingleOrDefault(r => r.IsCurrent);
            amount ??= currentRound?.TermsFixed == true ? currentRound.ApprovedAmount : claim.ClaimedAmount;

            if (amount < 0 || amount > claim.ClaimedAmount)
            {
                throw new ApiException(
                    400,
                    "Approved amount cannot be greater than the claimed amount or less than zero.");
            }
        }

        if (request is ResignationRequest resignation && approve && resignation.Status == ResignationStatus.Pending)
        {
            var currentRound = request.ApprovalRounds.SingleOrDefault(r => r.IsCurrent);
            exit ??= currentRound?.TermsFixed == true
                         ? currentRound.ApprovedLastWorkingDay
                         : resignation.RequestedLastWorkingDay;
        }

        var final = await new ApprovalExecutionEngine(db).DecideAsync(
                        request,
                        user,
                        token,
                        approve,
                        reason,
                        ct,
                        amount,
                        exit,
                        waive.Value,
                        overrideDecision);

        var cancelledLeaves = new List<LeaveRequest>();
        var cancelledWfh = new List<WfhRequest>();

        if (final)
        {
            var round = request.ApprovalRounds.Single(r => r.IsCurrent);
            await FinalizeAsync(
                request,
                round,
                approve,
                reason,
                ct,
                cancelledLeaves,
                cancelledWfh);
        }

        await db.SaveChangesAsync(ct);
        if (transaction != null)
            await transaction.CommitAsync(ct);

        if (final && transaction != null)
            await PublishAfterCommitAsync(request, cancelledLeaves, cancelledWfh);

        return request;
    }

    internal static bool Pending(IApprovalRequest request)
        => request switch
        {
            LeaveRequest r => r.Status == RequestStatus.Pending,
            WfhRequest r => r.Status == RequestStatus.Pending,
            AttendanceRegularizationRequest r => r.Status == RequestStatus.Pending,
            ReimbursementClaim r => r.Status == RequestStatus.Pending,
            ResignationRequest r => r.Status is ResignationStatus.Pending or ResignationStatus.WithdrawalPending,
            _ => false
        };

    private async Task<Guid> EmployeeIdAsync(ApprovalRequestType type,
                                             Guid id,
                                             CancellationToken ct,
                                             bool overrideDecision = false)
    {
        IQueryable<T> Scope<T>(IQueryable<T> query) where T : class
        {
            var scoped = query.AuthorizeScope(
                user,
                ApprovalExecutionEngine.Permission(type),
                includeApprovals: !overrideDecision);

            return overrideDecision
                       ? scoped.AuthorizeScope(user, AppPermissions.ApprovalsOverride, includeApprovals: false)
                       : scoped;
        }

        var employee = type switch
        {
            ApprovalRequestType.Leave => await Scope(db.LeaveRequests)
                                               .Where(r => r.Id == id)
                                               .Select(r => (Guid?)r.EmployeeId)
                                               .SingleOrDefaultAsync(ct),
            ApprovalRequestType.Wfh => await Scope(db.WfhRequests)
                                             .Where(r => r.Id == id)
                                             .Select(r => (Guid?)r.EmployeeId)
                                             .SingleOrDefaultAsync(ct),
            ApprovalRequestType.AttendanceRegularization => await Scope(db.AttendanceRegularizationRequests)
                                                                  .Where(r => r.Id == id)
                                                                  .Select(r => (Guid?)r.EmployeeId)
                                                                  .SingleOrDefaultAsync(ct),
            ApprovalRequestType.ReimbursementClaim => await Scope(db.ReimbursementClaims)
                                                            .Where(r => r.Id == id)
                                                            .Select(r => (Guid?)r.EmployeeId)
                                                            .SingleOrDefaultAsync(ct),
            _ => await Scope(db.ResignationRequests)
                       .Where(r => r.Id == id)
                       .Select(r => (Guid?)r.EmployeeId)
                       .SingleOrDefaultAsync(ct)
        };

        return employee ?? throw new ApiException(404, "Request not found.");
    }

    private Task<int> LockRequestAsync(ApprovalRequestType type, Guid id, CancellationToken ct)
    {
        var organizationId = user.OrganizationId!.Value;
        FormattableString query = type switch
        {
            ApprovalRequestType.Leave =>
                $"""SELECT 1 FROM "LeaveRequests" WHERE "OrganizationId" = {organizationId} AND "Id" = {id} AND "DeletedAt" IS NULL FOR UPDATE""",
            ApprovalRequestType.Wfh =>
                $"""SELECT 1 FROM "WfhRequests" WHERE "OrganizationId" = {organizationId} AND "Id" = {id} AND "DeletedAt" IS NULL FOR UPDATE""",
            ApprovalRequestType.AttendanceRegularization =>
                $"""SELECT 1 FROM "AttendanceRegularizationRequests" WHERE "OrganizationId" = {organizationId} AND "Id" = {id} AND "DeletedAt" IS NULL FOR UPDATE""",
            ApprovalRequestType.ReimbursementClaim =>
                $"""SELECT 1 FROM "ReimbursementClaims" WHERE "OrganizationId" = {organizationId} AND "Id" = {id} AND "DeletedAt" IS NULL FOR UPDATE""",
            ApprovalRequestType.Resignation =>
                $"""SELECT 1 FROM "ResignationRequests" WHERE "OrganizationId" = {organizationId} AND "Id" = {id} AND "DeletedAt" IS NULL FOR UPDATE""",
            _ => throw new ArgumentOutOfRangeException(nameof(type))
        };

        return db.Database.ExecuteSqlAsync(query, ct);
    }

    private async Task<IApprovalRequest> LoadAsync(ApprovalRequestType type, Guid id, CancellationToken ct)
        => type switch
        {
            ApprovalRequestType.Leave => await db.LeaveRequests.Include(r => r.Employee).ThenInclude(e => e.User)
                                                 .Include(r => r.Proof)
                                                 .Include(r => r.ApprovalRounds)
                                                 .ThenInclude(r => r.Steps)
                                                 .SingleAsync(r => r.Id == id, ct),
            ApprovalRequestType.Wfh => await db
                                             .WfhRequests
                                             .Include(r => r
                                                 .Employee)
                                             .ThenInclude(e => e.ProfileImage)
                                             .Include(r => r.Employee).ThenInclude(e => e.User)
                                             .Include(r => r.Allocations)
                                             .ThenInclude(a => a.Balance)
                                             .Include(r => r.ApprovalRounds)
                                             .ThenInclude(r => r.Steps)
                                             .SingleAsync(r => r.Id == id, ct),
            ApprovalRequestType.AttendanceRegularization => await db.AttendanceRegularizationRequests
                                                                    .Include(r => r.Employee).ThenInclude(e => e.User)
                                                                    .Include(r => r.ApprovalRounds)
                                                                    .ThenInclude(r => r.Steps)
                                                                    .SingleAsync(r => r.Id == id, ct),
            ApprovalRequestType.ReimbursementClaim => await db.ReimbursementClaims
                                                              .Include(r => r.Employee)
                                                              .ThenInclude(e => e.ProfileImage).Include(r => r.Employee)
                                                              .ThenInclude(e => e.User)
                                                              .Include(r => r.ReimbursementComponent)
                                                              .Include(r => r.ProofFile)
                                                              .Include(r => r.ApprovalRounds)
                                                              .ThenInclude(r => r.Steps)
                                                              .SingleAsync(r => r.Id == id, ct),
            _ => await db.ResignationRequests.Include(r => r.Employee).Include(r => r.EmployeeSeparation)
                         .Include(r => r.ApprovalRounds)
                         .ThenInclude(r => r.Steps)
                         .SingleAsync(r => r.Id == id, ct)
        };

    private async Task FinalizeAsync(IApprovalRequest request,
                                     ApprovalRound round,
                                     bool approve,
                                     string? reason,
                                     CancellationToken ct,
                                     List<LeaveRequest>? cancelledLeaves = null,
                                     List<WfhRequest>? cancelledWfh = null)
    {
        var now = clock.GetUtcNow().UtcDateTime;

        switch (request)
        {
            case LeaveRequest leave:
                if (leave.Type != LeaveType.Unpaid)
                {
                    var balance =
                        await db.LeaveBalances.SingleOrDefaultAsync(
                            b => b.EmployeeId == leave.EmployeeId && b.LeaveType == leave.Type,
                            ct) ??
                        throw new ApiException(409, "A leave balance is required for final approval.");

                    if (balance.PendingDays < leave.TotalDays)
                        throw new ApiException(409, "The leave reservation is unavailable.");

                    var statutory = await StatutoryLeaveAllocations.ResolveAsync(db, leave, balance, approve, ct);
                    balance.PendingDays -= leave.TotalDays;

                    if (approve)
                    {
                        if (balance.Balance < leave.TotalDays)
                            throw new ApiException(409, "Insufficient leave balance at final approval.");

                        balance.Balance -= leave.TotalDays;
                        var actor = await db.Employees.Where(e => e.Id == user.EmployeeId)
                                            .Select(e => e.User.FirstName +
                                                         " " +
                                                         e.User.LastName +
                                                         " (" +
                                                         e.EmployeeCode +
                                                         ")")
                                            .SingleAsync(ct);
                        var transaction = new LeaveTransaction
                        {
                            OrganizationId = leave.OrganizationId,
                            EmployeeId = leave.EmployeeId,
                            LeaveType = leave.Type,
                            Type = LeaveTransactionType.Debit,
                            Change = -leave.TotalDays,
                            OrganizationEarnedChange =
                                leave.Type == LeaveType.Earned ? statutory - leave.TotalDays : null,
                            ReferenceId = leave.Id,
                            BranchId = leave.BranchId,
                            Note = $"Leave approved by {actor}"
                        };
                        db.LeaveTransactions.Add(transaction);
                    }
                }

                leave.Status = approve ? RequestStatus.Approved : RequestStatus.Rejected;

                if (approve)
                {
                    leave.ApprovedAt = now;
                    leave.ApprovedById = round.Steps.Count == 0 ? null : user.EmployeeId;
                }
                else
                {
                    leave.RejectedAt = now;
                    leave.RejectedById = user.EmployeeId;
                    leave.RejectedReason = reason;
                }

                break;
            case WfhRequest wfh:
                await db.Entry(wfh)
                        .Collection(r => r.Allocations)
                        .Query()
                        .Include(a => a.Balance)
                        .LoadAsync(ct);
                await WfhWorkflow.ApplyTerminalAsync(
                    db,
                    timezone,
                    timesheetSync,
                    clock,
                    request.OrganizationId,
                    wfh,
                    approve ? WfhAction.Approve : WfhAction.Reject,
                    user.EmployeeId!.Value,
                    reason,
                    ct);

                break;
            case AttendanceRegularizationRequest regularization:
                if (approve)
                {
                    await RegularizationWorkflow.ApproveAsync(
                        db,
                        regularization,
                        timezone,
                        clock,
                        timesheetSync,
                        ct);
                    regularization.Status = RequestStatus.Approved;
                    regularization.ApprovedAt = now;
                    regularization.ApprovedById = user.EmployeeId;
                }
                else
                {
                    regularization.Status = RequestStatus.Rejected;
                    regularization.RejectedAt = now;
                    regularization.RejectedById = user.EmployeeId;
                    regularization.RejectedReason = reason;
                }

                break;
            case ReimbursementClaim claim:
                await ReimbursementReservations.ReleaseAsync(db, claim, ct);

                if (approve)
                {
                    await ApproveClaimAsync(claim, round.ApprovedAmount ?? claim.ClaimedAmount, ct);
                    claim.ApprovedAt = now;
                    claim.ApprovedById = round.Steps.Count == 0 ? null : user.EmployeeId;
                }
                else
                {
                    claim.Status = RequestStatus.Rejected;
                    claim.RejectedAt = now;
                    claim.RejectedById = user.EmployeeId;
                    claim.RejectedReason = reason;
                }

                break;
            case ResignationRequest resignation:
                var leaves = cancelledLeaves ?? [];
                var wfhs = cancelledWfh ?? [];
                var action = round.Purpose switch
                {
                    ApprovalPurpose.Withdrawal when approve => ResignationAction.ApproveWithdrawal,
                    ApprovalPurpose.Withdrawal => ResignationAction.RejectWithdrawal,
                    _ when approve => ResignationAction.Approve,
                    _ => ResignationAction.Reject
                };
                await ResignationWorkflow.ApplyActionAsync(
                    db,
                    user,
                    clock,
                    timezone,
                    timesheetSync,
                    resignation,
                    action,
                    new()
                    {
                        Reason = reason,
                        ApprovedLastWorkingDay = round.ApprovedLastWorkingDay ?? resignation.RequestedLastWorkingDay,
                        WaiveNoticeShortfall = round.WaiveNoticeShortfall
                    },
                    leaves,
                    wfhs,
                    ct);

                break;
        }
    }

    private async Task ApproveClaimAsync(ReimbursementClaim claim, decimal amount, CancellationToken ct)
    {
        var balance = await ReimbursementReservations.GetReservedBalanceAsync(db, claim, ct);

        if (amount > balance.AvailableBalance)
            throw new ApiException(409, "Approved amount exceeds the available reimbursement balance.");

        balance.ClaimedSoFar += amount;
        claim.ApprovedAmount = amount;
        claim.Status = RequestStatus.Approved;
    }

    private static async Task PublishAfterCommitAsync(IApprovalRequest request,
                                                      List<LeaveRequest> cancelledLeaves,
                                                      List<WfhRequest> cancelledWfh)
    {
        await PublishAsync(request);

        foreach (var leave in cancelledLeaves)
        {
            await new LeaveCancelledEvent
            {
                OrganizationId = leave.OrganizationId,
                BranchId = leave.BranchId,
                EmployeeId = leave.EmployeeId,
                LeaveRequestId = leave.Id,
                StartDate = leave.StartDate,
                EndDate = leave.EndDate
            }.PublishAsync(Mode.WaitForNone, CancellationToken.None);
        }

        foreach (var wfh in cancelledWfh)
            await WfhEvents.PublishAsync(wfh);
    }

    public static Task PublishAsync(IApprovalRequest request)
        => request switch
        {
            LeaveRequest r when r.Status == RequestStatus.Approved => new LeaveApprovedEvent
            {
                OrganizationId = r.OrganizationId,
                BranchId = r.BranchId,
                EmployeeId = r.EmployeeId,
                LeaveRequestId = r.Id,
                StartDate = r.StartDate,
                EndDate = r.EndDate,
                TotalDays = r.TotalDays
            }.PublishAsync(Mode.WaitForNone, CancellationToken.None),
            LeaveRequest r when r.Status == RequestStatus.Rejected => new LeaveRejectedEvent
            {
                OrganizationId = r.OrganizationId,
                BranchId = r.BranchId,
                EmployeeId = r.EmployeeId,
                LeaveRequestId = r.Id,
                StartDate = r.StartDate,
                EndDate = r.EndDate,
                RejectedReason = r.RejectedReason ?? string.Empty
            }.PublishAsync(Mode.WaitForNone, CancellationToken.None),
            WfhRequest r when r.Status != RequestStatus.Pending => WfhEvents.PublishAsync(r),
            AttendanceRegularizationRequest r when r.Status != RequestStatus.Pending => RegularizationWorkflow
                .PublishAsync(r),
            ReimbursementClaim r when r.Status == RequestStatus.Approved => new ReimbursementApprovedEvent
            {
                OrganizationId = r.OrganizationId,
                BranchId = r.BranchId,
                EmployeeId = r.EmployeeId,
                ClaimId = r.Id,
                ApprovedAmount = r.ApprovedAmount
            }.PublishAsync(Mode.WaitForNone, CancellationToken.None),
            ReimbursementClaim r when r.Status == RequestStatus.Rejected => new ReimbursementRejectedEvent
            {
                OrganizationId = r.OrganizationId,
                BranchId = r.BranchId,
                EmployeeId = r.EmployeeId,
                ClaimId = r.Id
            }.PublishAsync(Mode.WaitForNone, CancellationToken.None),
            ResignationRequest r when r.ApprovalRounds.Any(a
                    => a.IsCurrent &&
                       a.Purpose == ApprovalPurpose.Withdrawal &&
                       a.Status == ApprovalRoundStatus.Rejected)
                => ResignationWorkflow.PublishAsync(r, new ResignationWithdrawalRejectedEvent()),
            ResignationRequest r when r.ApprovalRounds.Any(a
                    => a.IsCurrent &&
                       a.Purpose == ApprovalPurpose.Withdrawal &&
                       a.Status == ApprovalRoundStatus.Approved)
                => ResignationWorkflow.PublishAsync(r, new ResignationWithdrawalApprovedEvent()),
            ResignationRequest r when r.Status == ResignationStatus.Approved => ResignationWorkflow.PublishAsync(
                r,
                new ResignationApprovedEvent()),
            ResignationRequest r when r.Status == ResignationStatus.Rejected => ResignationWorkflow.PublishAsync(
                r,
                new ResignationRejectedEvent()),
            ResignationRequest r when r.Status == ResignationStatus.Withdrawn => ResignationWorkflow.PublishAsync(
                r,
                new ResignationWithdrawalApprovedEvent()),
            _ => Task.CompletedTask
        };
}