using Seyal.Data;
using Seyal.Domain.Entities.Approvals;
using Seyal.Features.Attendance.Regularizations;
using Seyal.Features.Attendance.Wfh;
using Seyal.Features.CoreHR.Resignations;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;

namespace Seyal.Features.Approvals;

public sealed class ApprovalDetailQueries(AppDbContext db,
                                          ICurrentUserService user,
                                          IStorageService storage)
{
    public async Task<ApprovalDetailResponse> ReadAsync(Guid approvalId, HttpContext http, CancellationToken ct)
    {
        var item = await ApprovalInboxQueries.Visible(db, user, true)
                                             .SingleOrDefaultAsync(r => r.ApprovalId == approvalId, ct) ??
                   throw new ApiException(404, "Approval not found.");
        var id = item.TargetRequestId;
        var cdn = storage.PublicCdnPrefix;
        ApprovalEvidence evidence = item.RequestType switch
        {
            ApprovalRequestType.Leave => new LeaveApprovalEvidence(
                await db.LeaveRequests.AsNoTracking()
                        .Where(r => r.Id == id).Select(ApprovalResponseQueries.LeaveProjection(cdn))
                        .WithApprovalCapabilities(user).SingleAsync(ct)),
            ApprovalRequestType.Wfh => new WfhApprovalEvidence(
                await WfhRequestQueries.Project(db.WfhRequests.AsNoTracking().Where(r => r.Id == id), cdn)
                                       .WithApprovalCapabilities(user).SingleAsync(ct)),
            ApprovalRequestType.AttendanceRegularization => new RegularizationApprovalEvidence(
                await db.AttendanceRegularizationRequests.AsNoTracking().Where(r => r.Id == id)
                        .Select(RegularizationMapper.Projection(cdn)).WithApprovalCapabilities(user).SingleAsync(ct)),
            ApprovalRequestType.ReimbursementClaim => new ReimbursementApprovalEvidence(
                await db.ReimbursementClaims.AsNoTracking().Where(r => r.Id == id)
                        .Project(db, cdn).WithApprovalCapabilities(user)
                        .SingleAsync(ct)),
            ApprovalRequestType.Resignation => new ResignationApprovalEvidence(
                await db.ResignationRequests.AsNoTracking()
                        .Where(r => r.Id == id).Select(ResignationResponse.Projection(cdn))
                        .WithApprovalCapabilities(user).SingleAsync(ct)),
            _ => throw new ArgumentOutOfRangeException(nameof(item.RequestType))
        };
        var request = evidence switch
        {
            LeaveApprovalEvidence e => (ApprovalResponse)e.Request,
            WfhApprovalEvidence e => e.Request,
            RegularizationApprovalEvidence e => e.Request,
            ReimbursementApprovalEvidence e => e.Request,
            ResignationApprovalEvidence e => e.Request,
            _ => throw new ArgumentOutOfRangeException(nameof(evidence))
        };
        await ApprovalResponseQueries.PopulateAsync(http, request);
        if (evidence is WfhApprovalEvidence wfh)
            await WfhResponseNames.PopulateAsync(db, [wfh.Request], ct);

        var terms = await db.ApprovalRounds.AsNoTracking().Where(r => r.Id == approvalId)
                            .Select(r => new ApprovalTermsResponse(
                                r.TermsFixed,
                                r.ApprovedAmount,
                                r.ApprovedLastWorkingDay,
                                r.WaiveNoticeShortfall)).SingleAsync(ct);

        if (!terms.Fixed)
        {
            terms = evidence switch
            {
                ReimbursementApprovalEvidence e => terms with { ApprovedAmount = e.Request.ClaimedAmount },
                ResignationApprovalEvidence e when item.Purpose == ApprovalPurpose.Submission => terms with
                {
                    ApprovedLastWorkingDay = e.Request.RequestedLastWorkingDay, WaiveNoticeShortfall = false
                },
                _ => terms
            };
        }
        if (item.RequestType != ApprovalRequestType.Resignation || item.Purpose != ApprovalPurpose.Submission)
            terms = terms with { ApprovedLastWorkingDay = null, WaiveNoticeShortfall = null };

        return new()
        {
            ApprovalId = item.ApprovalId, TargetRequestId = id, RequestType = item.RequestType,
            Purpose = item.Purpose, RoundNumber = item.RoundNumber, IsCurrent = item.IsCurrent,
            RoundStatus = item.RoundStatus, Status = item.Status, EmployeeId = item.EmployeeId,
            EmployeeName = item.EmployeeName, EmployeeCode = item.EmployeeCode,
            BranchId = item.BranchId, BranchName = item.BranchName,
            DepartmentId = item.DepartmentId, DepartmentName = item.DepartmentName,
            CreatedAt = item.CreatedAt, Summary = item.Summary, ConcurrencyToken = item.ConcurrencyToken,
            CurrentApprovalId = item.CurrentApprovalId, CanApprove = item.CanApprove, CanReject = item.CanReject,
            CanOverride = item.CanOverride, MyApprovalStepStatus = item.MyApprovalStepStatus,
            MyApprovalStepConcurrencyToken = item.MyApprovalStepConcurrencyToken, CapabilitiesLoaded = true,
            ApprovalRounds = request.ApprovalRounds, ApprovalSteps = request.ApprovalSteps,
            Evidence = evidence, Terms = terms, DecisionFields = Fields(item, evidence, terms)
        };
    }

    private static List<ApprovalFieldDescriptor> Fields(ApprovalInboxItem item,
                                                        ApprovalEvidence evidence,
                                                        ApprovalTermsResponse terms)
    {
        var fields = new List<ApprovalFieldDescriptor>();

        foreach (var isOverride in new[] { false, true })
        {
            foreach (var decision in Enum.GetValues<ApprovalDecision>())
            {
                if (isOverride ? !item.CanOverride :
                    decision == ApprovalDecision.Approve ? !item.CanApprove : !item.CanReject)
                    continue;

                fields.Add(
                    new(
                        "reason",
                        "Reason",
                        ApprovalFieldType.Text,
                        decision,
                        isOverride,
                        isOverride || decision == ApprovalDecision.Reject,
                        false,
                        MaximumLength: 2000));

                if (decision != ApprovalDecision.Approve)
                    continue;

                var readOnly = terms.Fixed && !isOverride;

                if (evidence is ReimbursementApprovalEvidence claim)
                {
                    fields.Add(
                        new(
                            "terms.approvedAmount",
                            "Approved amount",
                            ApprovalFieldType.Money,
                            decision,
                            isOverride,
                            false,
                            readOnly,
                            terms.ApprovedAmount,
                            Minimum: 0,
                            Maximum: claim.Request.ClaimedAmount,
                            Currency: claim.Request.Currency));
                }

                if (evidence is ResignationApprovalEvidence && item.Purpose == ApprovalPurpose.Submission)
                {
                    fields.Add(
                        new(
                            "terms.approvedLastWorkingDay",
                            "Approved last working day",
                            ApprovalFieldType.Date,
                            decision,
                            isOverride,
                            false,
                            readOnly,
                            DateValue: terms.ApprovedLastWorkingDay));
                    fields.Add(
                        new(
                            "terms.waiveNoticeShortfall",
                            "Waive notice shortfall",
                            ApprovalFieldType.Boolean,
                            decision,
                            isOverride,
                            false,
                            readOnly,
                            BooleanValue: terms.WaiveNoticeShortfall));
                }
            }
        }

        return fields;
    }
}