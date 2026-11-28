using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.Common;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Domain.Services.Approvals;

public sealed class ApprovalExecutionEngine(AppDbContext db)
{
    public static ApprovalRequestType TypeOf(IApprovalRequest request)
        => request switch
        {
            LeaveRequest => ApprovalRequestType.Leave,
            WfhRequest => ApprovalRequestType.Wfh,
            AttendanceRegularizationRequest => ApprovalRequestType.AttendanceRegularization,
            ReimbursementClaim => ApprovalRequestType.ReimbursementClaim,
            ResignationRequest => ApprovalRequestType.Resignation,
            _ => throw new ArgumentOutOfRangeException(nameof(request))
        };

    public static string Permission(ApprovalRequestType type)
        => type switch
        {
            ApprovalRequestType.Leave => AppPermissions.LeavesApprove,
            ApprovalRequestType.Wfh or ApprovalRequestType.AttendanceRegularization => AppPermissions.AttendanceManage,
            ApprovalRequestType.ReimbursementClaim => AppPermissions.ReimbursementsApprove,
            _ => AppPermissions.ResignationsApprove
        };

    public async Task<ApprovalRound> MaterializeAsync(IApprovalRequest request,
                                                      CancellationToken ct,
                                                      ApprovalPurpose purpose = ApprovalPurpose.Submission,
                                                      bool approvalRequired = true)
    {
        var prior = await db.ApprovalRounds.Include(r => r.Steps)
                            .Where(r => r.TargetRequestId == request.Id && r.RequestType == TypeOf(request))
                            .ToListAsync(ct);
        var current = prior.Where(r => r.IsCurrent)
                           .ToArray();

        if (current.Length > 0)
        {
            // Release the unique current marker without flushing pending parent edits or changing its xmin.
            await db.ApprovalRounds.Where(r
                        => r.TargetRequestId == request.Id && r.RequestType == TypeOf(request) && r.IsCurrent)
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsCurrent, false), ct);

            foreach (var old in current)
            {
                await db.Entry(old)
                        .ReloadAsync(ct);
                Cancel(old, db.Clock.GetUtcNow().UtcDateTime);
            }
        }

        var chain = approvalRequired
                        ? await new ApprovalChainResolver(db).ResolveAsync(
                              request.EmployeeId,
                              TypeOf(request),
                              ct,
                              request switch
                              {
                                  AttendanceRegularizationRequest r => r.Date,
                                  ReimbursementClaim r => r.ClaimDate,
                                  ResignationRequest r => r.NoticeDate,
                                  _ => null
                              })
                        : new("{\"policyAutoApproval\":true}", []);
        var round = new ApprovalRound
        {
            OrganizationId = request.OrganizationId,
            EmployeeId = request.EmployeeId,
            BranchId = request.BranchId,
            BranchName = request.BranchName,
            DepartmentId = request.DepartmentId,
            DepartmentName = request.DepartmentName,
            RequestType = TypeOf(request),
            TargetRequestId = request.Id,
            Purpose = purpose,
            Number = prior.Select(r => r.Number)
                          .DefaultIfEmpty(0)
                          .Max() +
                     1,
            ConfigurationSnapshot = chain.ConfigurationSnapshot
        };

        switch (request)
        {
            case LeaveRequest r:
                round.LeaveRequest = r;
                round.LeaveRequestId = r.Id;

                break;
            case WfhRequest r:
                round.WfhRequest = r;
                round.WfhRequestId = r.Id;

                break;
            case AttendanceRegularizationRequest r:
                round.RegularizationRequest = r;
                round.RegularizationRequestId = r.Id;

                break;
            case ReimbursementClaim r:
                round.ReimbursementClaim = r;
                round.ReimbursementClaimId = r.Id;

                break;
            case ResignationRequest r:
                round.ResignationRequest = r;
                round.ResignationRequestId = r.Id;

                break;
        }

        foreach (var person in chain.Approvers)
        {
            round.Steps.Add(
                new()
                {
                    OrganizationId = round.OrganizationId,
                    EmployeeId = round.EmployeeId,
                    BranchId = round.BranchId,
                    BranchName = round.BranchName,
                    DepartmentId = round.DepartmentId,
                    DepartmentName = round.DepartmentName,
                    ApproverEmployeeId = person.EmployeeId,
                    ApproverName = person.Name,
                    DesignationTitle = person.DesignationTitle,
                    Source = person.Source,
                    ApproverTitle = person.InclusionReasons
                });
        }

        request.ApprovalRounds.Add(round);
        db.ApprovalRounds.Add(round);

        return round;
    }

    public async Task<bool> DecideAsync(IApprovalRequest request,
                                        ICurrentUserService user,
                                        string token,
                                        bool approve,
                                        string? comments,
                                        CancellationToken ct,
                                        decimal? amount = null,
                                        DateOnly? exit = null,
                                        bool waive = false,
                                        bool overrideDecision = false)
    {
        if (db.Database.CurrentTransaction == null)
            throw new InvalidOperationException("Approval decisions require a transaction.");

        if (!ConcurrencyTokenHelper.TryParseHeader(token, out var xmin))
            throw new ApiException(400, "Invalid If-Match token.");

        var permission = Permission(TypeOf(request));

        if (request.EmployeeId == user.EmployeeId && !user.GetScope(permission).IsGlobal)
            throw new ApiException(403, "Self-review requires global workflow approval authority.");

        var round = await db.ApprovalRounds.Include(r => r.Steps)
                            .SingleOrDefaultAsync(
                                r => r.TargetRequestId == request.Id && r.RequestType == TypeOf(request) && r.IsCurrent,
                                ct) ??
                    throw new ApiException(
                        409,
                        ApprovalWorkflow.Pending(request)
                            ? "The request has no approval round."
                            : "The request is not awaiting a decision.");

        RequestApprovalStep? actorStep = null;

        if (overrideDecision)
        {
            if (((BaseEntity)request).xmin != xmin)
                throw new ApiException(412, "The request changed concurrently.");
        }
        else
        {
            actorStep = round.Steps.SingleOrDefault(s => s.ApproverEmployeeId == user.EmployeeId) ??
                        throw new ApiException(
                            403,
                            "You are not an assigned approver. Administrative decisions require an explicit override.");

            if (actorStep.xmin != xmin && ((BaseEntity)request).xmin != xmin)
                throw new ApiException(412, "The request or your approval step changed concurrently.");

            db.Entry(actorStep).Property(s => s.xmin).OriginalValue = actorStep.xmin;
        }

        if (round.Status != ApprovalRoundStatus.Pending || !ApprovalWorkflow.Pending(request))
            throw new ApiException(409, "The request is not awaiting a decision.");

        var now = db.Clock.GetUtcNow().UtcDateTime;

        if (!approve && string.IsNullOrWhiteSpace(comments))
            throw new ApiException(400, "A rejection reason is required.");

        if (comments?.Length > 2000)
            throw new ApiException(400, "Comments cannot exceed 2000 characters.");

        if (overrideDecision)
        {
            var report = await db.EmployeeSupervisors.AnyAsync(
                             s => s.EmployeeId == request.EmployeeId && s.SupervisorId == user.EmployeeId,
                             ct);

            if (string.IsNullOrWhiteSpace(comments) ||
                !user.GetScope(AppPermissions.ApprovalsOverride)
                     .Allows(request.BranchId, request.DepartmentId, report) ||
                !user.GetScope(permission)
                     .Allows(request.BranchId, request.DepartmentId, report))
            {
                throw new ApiException(
                    403,
                    "Override requires a reason and both scoped override and workflow authority.");
            }

            round.OverrideActorEmployeeId = user.EmployeeId;
            round.OverrideReason = comments;

            foreach (var step in round.Steps.Where(s => s.Status == ApprovalStepStatus.Pending))
            {
                step.Status = ApprovalStepStatus.Cancelled;
                step.DecisionAt = now;
            }
        }
        else
        {
            var step = actorStep!;

            if (step.Status != ApprovalStepStatus.Pending)
                throw new ApiException(409, "Your approval step is already complete.");

            if (!await db.Employees.AnyAsync(e => e.Id == user.EmployeeId && e.Status == EmployeeStatus.Active, ct))
                throw new ApiException(403, "The assigned approver is no longer active.");

            step.Status = approve ? ApprovalStepStatus.Approved : ApprovalStepStatus.Rejected;
            step.DecisionAt = now;
            step.DecisionActorEmployeeId = user.EmployeeId;
            step.Comments = comments;
        }

        if (approve)
        {
            if (!overrideDecision &&
                round.TermsFixed &&
                ((amount.HasValue && amount != round.ApprovedAmount) ||
                 (exit.HasValue && exit != round.ApprovedLastWorkingDay) ||
                 waive != round.WaiveNoticeShortfall))
                throw new ApiException(409, "Approval terms must match the first approval.");

            if (!round.TermsFixed || overrideDecision)
            {
                round.ApprovedAmount = amount;
                round.ApprovedLastWorkingDay = exit;
                round.WaiveNoticeShortfall = waive;
                round.TermsFixed = true;
            }
        }

        var final = !approve || overrideDecision || round.Steps.All(s => s.Status == ApprovalStepStatus.Approved);

        if (final)
        {
            round.Status = approve ? ApprovalRoundStatus.Approved : ApprovalRoundStatus.Rejected;
            round.CompletedAt = now;

            if (!approve)
            {
                foreach (var pending in round.Steps.Where(s => s.Status == ApprovalStepStatus.Pending))
                {
                    pending.Status = ApprovalStepStatus.Cancelled;
                    pending.DecisionAt = now;
                }
            }
        }

        if (final)
        {
            // Votes use their own step version; terminal writes bind to the parent version read under its row lock.
            db.Entry((BaseEntity)request)
              .Property(x => x.xmin).OriginalValue = overrideDecision ? xmin : ((BaseEntity)request).xmin;
        }

        return final;
    }

    public static void Cancel(ApprovalRound round, DateTime? now = null)
    {
        if (round.Status != ApprovalRoundStatus.Pending)
            return;

        round.Status = ApprovalRoundStatus.Cancelled;
        round.CompletedAt = now;

        foreach (var step in round.Steps.Where(s => s.Status == ApprovalStepStatus.Pending))
        {
            step.Status = ApprovalStepStatus.Cancelled;
            step.DecisionAt = now;
        }
    }
}