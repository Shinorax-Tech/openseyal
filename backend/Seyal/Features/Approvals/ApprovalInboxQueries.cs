using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities.Approvals;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Approvals;

internal static class ApprovalInboxQueries
{
    public static IQueryable<ApprovalInboxItem> Visible(AppDbContext db,
                                                        ICurrentUserService user,
                                                        bool payrollAvailable,
                                                        ApprovalInboxView? view = null)
    {
        var leave = db.LeaveRequests.AsNoTracking()
                      .AuthorizeAnyScope(
                          user,
                          [AppPermissions.LeavesRead, AppPermissions.LeavesApprove],
                          true,
                          true,
                          includeApprovals: true)
                      .Select(r => new Source
                      {
                          Id = r.Id, RequestType = ApprovalRequestType.Leave,
                          EmployeeId = r.EmployeeId,
                          EmployeeName = r.Employee.User.FirstName + " " + r.Employee.User.LastName,
                          EmployeeCode = r.Employee.EmployeeCode, BranchId = r.BranchId, BranchName = r.BranchName,
                          DepartmentId = r.DepartmentId, DepartmentName = r.DepartmentName,
                          Status = r.Status.ToString(), Summary = r.Reason, ConcurrencyToken = r.xmin.ToString()
                      }).WithApprovalCapabilities(user);

        var wfh = db.WfhRequests.AsNoTracking()
                    .AuthorizeAnyScope(
                        user,
                        [AppPermissions.AttendanceRead, AppPermissions.AttendanceManage],
                        true,
                        true,
                        includeApprovals: true)
                    .Select(r => new Source
                    {
                        Id = r.Id, RequestType = ApprovalRequestType.Wfh,
                        EmployeeId = r.EmployeeId,
                        EmployeeName = r.Employee.User.FirstName + " " + r.Employee.User.LastName,
                        EmployeeCode = r.Employee.EmployeeCode, BranchId = r.BranchId, BranchName = r.BranchName,
                        DepartmentId = r.DepartmentId, DepartmentName = r.DepartmentName,
                        Status = r.Status.ToString(), Summary = r.Reason, ConcurrencyToken = r.xmin.ToString()
                    }).WithApprovalCapabilities(user);

        var attendanceRegularization = db.AttendanceRegularizationRequests.AsNoTracking()
                                         .AuthorizeAnyScope(
                                             user,
                                             [AppPermissions.AttendanceRead, AppPermissions.AttendanceManage],
                                             true,
                                             true,
                                             includeApprovals: true)
                                         .Select(r => new Source
                                         {
                                             Id = r.Id, RequestType = ApprovalRequestType.AttendanceRegularization,
                                             EmployeeId = r.EmployeeId,
                                             EmployeeName = r.Employee.User.FirstName + " " + r.Employee.User.LastName,
                                             EmployeeCode = r.Employee.EmployeeCode, BranchId = r.BranchId,
                                             BranchName = r.BranchName,
                                             DepartmentId = r.DepartmentId, DepartmentName = r.DepartmentName,
                                             Status = r.Status.ToString(), Summary = r.Reason,
                                             ConcurrencyToken = r.xmin.ToString()
                                         }).WithApprovalCapabilities(user);

        var reimbursementClaim = db.ReimbursementClaims.AsNoTracking()
                                   .AuthorizeAnyScope(
                                       user,
                                       [AppPermissions.ReimbursementsRead, AppPermissions.ReimbursementsApprove],
                                       true,
                                       true,
                                       includeApprovals: true)
                                   .Where(r => payrollAvailable)
                                   .Select(r => new Source
                                   {
                                       Id = r.Id, RequestType = ApprovalRequestType.ReimbursementClaim,
                                       EmployeeId = r.EmployeeId,
                                       EmployeeName = r.Employee.User.FirstName + " " + r.Employee.User.LastName,
                                       EmployeeCode = r.Employee.EmployeeCode, BranchId = r.BranchId,
                                       BranchName = r.BranchName,
                                       DepartmentId = r.DepartmentId, DepartmentName = r.DepartmentName,
                                       Status = r.Status.ToString(), Summary = r.Description,
                                       ConcurrencyToken = r.xmin.ToString()
                                   }).WithApprovalCapabilities(user);

        var resignation = db.ResignationRequests.AsNoTracking()
                            .AuthorizeAnyScope(
                                user,
                                [AppPermissions.ResignationsRead, AppPermissions.ResignationsApprove],
                                true,
                                true,
                                includeApprovals: true)
                            .Select(r => new Source
                            {
                                Id = r.Id, RequestType = ApprovalRequestType.Resignation,
                                EmployeeId = r.EmployeeId,
                                EmployeeName = r.Employee.User.FirstName + " " + r.Employee.User.LastName,
                                EmployeeCode = r.Employee.EmployeeCode, BranchId = r.BranchId,
                                BranchName = r.BranchName,
                                DepartmentId = r.DepartmentId, DepartmentName = r.DepartmentName,
                                Status = r.Status.ToString(), Summary = r.Reason, ConcurrencyToken = r.xmin.ToString()
                            }).WithApprovalCapabilities(user);

        var sources = leave.Concat(wfh).Concat(attendanceRegularization).Concat(reimbursementClaim).Concat(resignation);
        var actor = user.EmployeeId;
        var rounds = db.ApprovalRounds.AsNoTracking();

        if (view == ApprovalInboxView.Reviewed)
        {
            rounds = rounds.Where(r => r.OverrideActorEmployeeId == actor ||
                                       r.Steps.Any(s => s.DecisionActorEmployeeId == actor));
        }
        else if (view.HasValue)
            rounds = rounds.Where(r => r.IsCurrent && r.Status == ApprovalRoundStatus.Pending);

        var query = sources.Join(
            rounds,
            s => new { s.Id, s.RequestType },
            r => new { Id = r.TargetRequestId, r.RequestType },
            (s, r) => new ApprovalInboxItem
            {
                ApprovalId = r.Id, TargetRequestId = s.Id, RequestType = s.RequestType,
                Purpose = r.Purpose, RoundNumber = r.Number, IsCurrent = r.IsCurrent,
                RoundStatus = r.Status, Status = s.Status, EmployeeId = s.EmployeeId,
                EmployeeName = s.EmployeeName, EmployeeCode = s.EmployeeCode,
                BranchId = r.BranchId, BranchName = r.BranchName,
                DepartmentId = r.DepartmentId, DepartmentName = r.DepartmentName,
                CreatedAt = r.CreatedAt, Summary = s.Summary, ConcurrencyToken = s.ConcurrencyToken,
                CurrentApprovalId = s.CurrentApprovalId,
                CanApprove = r.IsCurrent && r.Status == ApprovalRoundStatus.Pending && s.CanApprove,
                CanReject = r.IsCurrent && r.Status == ApprovalRoundStatus.Pending && s.CanReject,
                CanOverride = r.IsCurrent && r.Status == ApprovalRoundStatus.Pending && s.CanOverride,
                MyApprovalStepStatus = r.Steps.Where(a => a.ApproverEmployeeId == actor)
                                        .Select(a => (ApprovalStepStatus?)a.Status).FirstOrDefault(),
                MyApprovalStepConcurrencyToken = r.Steps.Where(a => a.ApproverEmployeeId == actor)
                                                  .Select(a => a.xmin.ToString()).FirstOrDefault(),
                CapabilitiesLoaded = true
            });

        return view switch
        {
            ApprovalInboxView.Assigned => query.Where(r => r.CanApprove || r.CanReject),
            ApprovalInboxView.Overrides => query.Where(r => r.CanOverride),
            _ => query
        };
    }

    private sealed class Source : ApprovalResponse
    {
        public override Guid ApprovalRequestId => Id;
        public Guid Id { get; set; }
        public ApprovalRequestType RequestType { get; set; }
        public Guid EmployeeId { get; set; }
        public string EmployeeName { get; set; } = "";
        public string? EmployeeCode { get; set; }
        public Guid BranchId { get; set; }
        public string BranchName { get; set; } = "";
        public Guid? DepartmentId { get; set; }
        public string? DepartmentName { get; set; }
        public string Status { get; set; } = "";
        public string Summary { get; set; } = "";
        public string ConcurrencyToken { get; set; } = "";
    }
}