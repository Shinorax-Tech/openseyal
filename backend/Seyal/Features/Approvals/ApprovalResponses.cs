using System.Linq.Expressions;
using System.Text.Json.Serialization;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Domain.Services.Approvals;
using Seyal.Features.Attendance.Regularizations;
using Seyal.Features.Attendance.Wfh;
using Seyal.Features.LeaveManagement;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Approvals;

public abstract class ApprovalResponse
{
    [JsonIgnore]
    public abstract Guid ApprovalRequestId { get; }

    public bool CanApprove { get; set; }
    public bool CanReject { get; set; }
    public bool CanOverride { get; set; }
    public Guid? CurrentApprovalId { get; set; }
    public ApprovalStepStatus? MyApprovalStepStatus { get; set; }

    /// <summary>Use this step token or the current request token as If-Match for assigned approval/rejection votes.</summary>
    public string? MyApprovalStepConcurrencyToken { get; set; }

    public List<ApprovalRoundResponse> ApprovalRounds { get; set; } = [];
    public List<ApprovalStepResponse> ApprovalSteps { get; set; } = [];

    [JsonIgnore]
    public bool CapabilitiesLoaded { get; set; }
}

public sealed record ApprovalRoundResponse(Guid Id,
                                           int Number,
                                           ApprovalPurpose Purpose,
                                           bool IsCurrent,
                                           ApprovalRoundStatus Status,
                                           bool TermsFixed,
                                           decimal? ApprovedAmount,
                                           DateOnly? ApprovedLastWorkingDay,
                                           bool WaiveNoticeShortfall,
                                           Guid? OverrideActorEmployeeId,
                                           string? OverrideActorName,
                                           string? OverrideReason,
                                           DateTime? CompletedAt);

public sealed record ApprovalStepResponse(Guid Id,
                                          int RoundNumber,
                                          ApprovalPurpose Purpose,
                                          bool IsCurrent,
                                          Guid ApproverEmployeeId,
                                          string ApproverName,
                                          string? DesignationTitle,
                                          ApprovalStepSource Source,
                                          string InclusionReasons,
                                          ApprovalStepStatus Status,
                                          DateTime? DecisionAt,
                                          Guid? DecisionActorEmployeeId,
                                          string? DecisionActorName,
                                          string? Comments,
                                          string ConcurrencyToken);

public sealed class ApprovalCapabilityRow : ApprovalResponse
{
    public Guid Id { get; set; }

    [JsonIgnore]
    public override Guid ApprovalRequestId => Id;
}

public static class ApprovalResponseQueries
{
    public static Expression<Func<LeaveRequest, EmployeeLeaveRequestResponse>> LeaveProjection(string cdnPrefix)
        => r => new()
        {
            Id = r.Id,
            EmployeeId = r.EmployeeId,
            EmployeeName = r.Employee.User.FirstName + " " + r.Employee.User.LastName,
            EmployeeCode = r.Employee.EmployeeCode,
            EmployeeProfileImageUrl =
                r.Employee.ProfileImage != null ? cdnPrefix + r.Employee.ProfileImage.ObjectKey : null,
            BranchId = r.BranchId,
            BranchName = r.BranchName,
            DepartmentId = r.DepartmentId,
            DepartmentName = r.DepartmentName,
            StartDate = r.StartDate,
            EndDate = r.EndDate,
            PartialStartAt = r.PartialStartAt,
            PartialEndAt = r.PartialEndAt,
            TotalDays = r.TotalDays,
            Reason = r.Reason,
            Status = r.Status,
            Type = r.Type,
            ProofId = r.ProofId,
            ProofFileName = r.Proof != null ? r.Proof.Name : null,
            CreatedAt = r.CreatedAt,
            DeletedAt = r.DeletedAt,
            RejectedReason = r.RejectedReason,
            ConcurrencyToken = r.xmin.ToString()
        };

    public static Expression<Func<LeaveRequest, MyLeaveRequestResponse>> MyLeaveProjection()
        => lr => new()
        {
            DeletedAt = lr.DeletedAt,
            Id = lr.Id,
            StartDate = lr.StartDate,
            EndDate = lr.EndDate,
            PartialStartAt = lr.PartialStartAt,
            PartialEndAt = lr.PartialEndAt,
            TotalDays = lr.TotalDays,
            Reason = lr.Reason,
            Status = lr.Status,
            RejectedReason = lr.RejectedReason,
            Type = lr.Type,
            ProofId = lr.ProofId,
            ProofFileName = lr.Proof != null ? lr.Proof.Name : null,
            CreatedAt = lr.CreatedAt,
            ApprovedAt = lr.ApprovedAt,
            RejectedAt = lr.RejectedAt,
            ConcurrencyToken = lr.xmin.ToString()
        };

    public static IQueryable<T> WithApprovalCapabilities<T>(this IQueryable<T> query, ICurrentUserService user)
        => query.Provider.CreateQuery<T>(new CapabilityVisitor(user).Visit(query.Expression));

    public static IQueryable<T> Actionable<T>(this IQueryable<T> query, bool only)
        where T : ApprovalResponse
        => only ? query.Where(r => r.CanApprove || r.CanReject || r.CanOverride) : query;

    public static async Task<T> EnrichAsync<T>(HttpContext http, T response)
        where T : ApprovalResponse
    {
        await PopulateAsync(http, response);

        return response;
    }

    public static async Task<Paging<T>> EnrichAsync<T>(HttpContext http, Paging<T> page)
        where T : ApprovalResponse
    {
        var rows = page.Data.ToArray();

        if (rows.Any(r => !r.CapabilitiesLoaded))
        {
            throw new InvalidOperationException(
                "Approval list projections must apply WithApprovalCapabilities before Gridify paging.");
        }

        await PopulateRowsAsync(http, rows, false);
        page.Data = rows;

        return page;
    }

    public static Task PopulateAsync<T>(HttpContext http, T response)
        where T : ApprovalResponse
        => PopulateRowsAsync(http, [response], true);

    private static async Task PopulateRowsAsync(HttpContext http,
                                                IReadOnlyCollection<ApprovalResponse> rows,
                                                bool loadSingleCapabilities)
    {
        if (rows.Count == 0)
            return;

        var db = http.RequestServices.GetRequiredService<AppDbContext>();
        var user = http.RequestServices.GetRequiredService<ICurrentUserService>();
        var ct = http.RequestAborted;

        foreach (var group in rows.GroupBy(Kind))
        {
            var ids = group.Select(r => r.ApprovalRequestId)
                           .ToArray();
            var capabilities = loadSingleCapabilities && group.Any(r => !r.CapabilitiesLoaded)
                                   ? await ReadCapabilitiesAsync(
                                         group.Key,
                                         ids,
                                         db,
                                         user,
                                         ct)
                                   : [];
            var capabilitiesById = capabilities.ToDictionary(c => c.Id);
            var history = await db.ApprovalRounds.AsNoTracking()
                                  .Where(r => ids.Contains(r.TargetRequestId) && r.RequestType == group.Key)
                                  .OrderBy(r => r.Number)
                                  .Select(r => new
                                  {
                                      r.Id,
                                      r.TargetRequestId,
                                      Round = new ApprovalRoundResponse(
                                          r.Id,
                                          r.Number,
                                          r.Purpose,
                                          r.IsCurrent,
                                          r.Status,
                                          r.TermsFixed,
                                          r.ApprovedAmount,
                                          r.ApprovedLastWorkingDay,
                                          r.WaiveNoticeShortfall,
                                          r.OverrideActorEmployeeId,
                                          db.Employees.Where(e => e.Id == r.OverrideActorEmployeeId)
                                            .Select(e => e.User.FirstName + " " + e.User.LastName)
                                            .FirstOrDefault(),
                                          r.OverrideReason,
                                          r.CompletedAt),
                                      Steps = r.Steps.OrderBy(s => s.ApproverName)
                                               .Select(s => new ApprovalStepResponse(
                                                   s.Id,
                                                   r.Number,
                                                   r.Purpose,
                                                   r.IsCurrent,
                                                   s.ApproverEmployeeId,
                                                   s.ApproverName,
                                                   s.DesignationTitle,
                                                   s.Source,
                                                   s.ApproverTitle,
                                                   s.Status,
                                                   s.DecisionAt,
                                                   s.DecisionActorEmployeeId,
                                                   db.Employees.Where(e => e.Id == s.DecisionActorEmployeeId)
                                                     .Select(e => e.User.FirstName + " " + e.User.LastName)
                                                     .FirstOrDefault(),
                                                   s.Comments,
                                                   s.xmin.ToString()))
                                               .ToList()
                                  })
                                  .AsSingleQuery()
                                  .ToListAsync(ct);
            var roundsByRequest = history.ToLookup(r => r.TargetRequestId, r => r.Round);
            var currentByRequest = history.Where(r => r.Round.IsCurrent)
                                          .ToDictionary(r => r.TargetRequestId, r => (Guid?)r.Id);
            var stepsByRequest = history.SelectMany(r => r.Steps.Select(s => new { r.TargetRequestId, Step = s }))
                                        .ToLookup(s => s.TargetRequestId, s => s.Step);

            foreach (var row in group)
            {
                var id = row.ApprovalRequestId;

                if (capabilitiesById.TryGetValue(id, out var capability))
                {
                    row.CanApprove = capability.CanApprove;
                    row.CanReject = capability.CanReject;
                    row.CanOverride = capability.CanOverride;
                    row.MyApprovalStepStatus = capability.MyApprovalStepStatus;
                    row.MyApprovalStepConcurrencyToken = capability.MyApprovalStepConcurrencyToken;
                    row.CurrentApprovalId = capability.CurrentApprovalId;
                    row.CapabilitiesLoaded = true;
                }

                row.CurrentApprovalId ??= currentByRequest.GetValueOrDefault(id);
                row.ApprovalRounds = roundsByRequest[id].ToList();
                row.ApprovalSteps = stepsByRequest[id].ToList();
            }
        }
    }

    private static ApprovalRequestType Kind(ApprovalResponse row)
        => row switch
        {
            EmployeeLeaveRequestResponse or MyLeaveRequestResponse => ApprovalRequestType.Leave,
            ApprovalInboxItem r => r.RequestType,
            WfhRequestResponse => ApprovalRequestType.Wfh,
            RegularizationResponse => ApprovalRequestType.AttendanceRegularization,
            ReimbursementClaimResponse => ApprovalRequestType.ReimbursementClaim,
            _ => ApprovalRequestType.Resignation
        };

    private static async Task<List<ApprovalCapabilityRow>> ReadCapabilitiesAsync(ApprovalRequestType type,
        Guid[] ids,
        AppDbContext db,
        ICurrentUserService user,
        CancellationToken ct)
        => type switch
        {
            ApprovalRequestType.Leave => await db.LeaveRequests.AsNoTracking()
                                                 .Where(r => ids.Contains(r.Id))
                                                 .Select(r => new ApprovalCapabilityRow
                                                 {
                                                     Id = r.Id
                                                 })
                                                 .WithApprovalCapabilities(user)
                                                 .ToListAsync(ct),
            ApprovalRequestType.Wfh => await db.WfhRequests.AsNoTracking()
                                               .Where(r => ids.Contains(r.Id))
                                               .Select(r => new ApprovalCapabilityRow
                                               {
                                                   Id = r.Id
                                               })
                                               .WithApprovalCapabilities(user)
                                               .ToListAsync(ct),
            ApprovalRequestType.AttendanceRegularization => await db.AttendanceRegularizationRequests.AsNoTracking()
                                                                    .Where(r => ids.Contains(r.Id))
                                                                    .Select(r => new ApprovalCapabilityRow
                                                                    {
                                                                        Id = r.Id
                                                                    })
                                                                    .WithApprovalCapabilities(user)
                                                                    .ToListAsync(ct),
            ApprovalRequestType.ReimbursementClaim => await db.ReimbursementClaims.AsNoTracking()
                                                              .Where(r => ids.Contains(r.Id))
                                                              .Select(r => new ApprovalCapabilityRow
                                                              {
                                                                  Id = r.Id
                                                              })
                                                              .WithApprovalCapabilities(user)
                                                              .ToListAsync(ct),
            _ => await db.ResignationRequests.AsNoTracking()
                         .Where(r => ids.Contains(r.Id))
                         .Select(r => new ApprovalCapabilityRow
                         {
                             Id = r.Id
                         })
                         .WithApprovalCapabilities(user)
                         .ToListAsync(ct)
        };

    private sealed class CapabilityVisitor(ICurrentUserService user) : ExpressionVisitor
    {
        protected override Expression VisitMemberInit(MemberInitExpression node)
        {
            if (!typeof(ApprovalResponse).IsAssignableFrom(node.Type))
                return base.VisitMemberInit(node);

            var finder = new RequestParameterFinder();
            foreach (var binding in node.Bindings.OfType<MemberAssignment>())
                finder.Visit(binding.Expression);

            if (finder.Parameter is not { } request)
                return base.VisitMemberInit(node);

            var type = request.Type == typeof(LeaveRequest)
                           ? ApprovalRequestType.Leave
                           : request.Type == typeof(WfhRequest)
                               ? ApprovalRequestType.Wfh
                               : request.Type == typeof(AttendanceRegularizationRequest)
                                   ? ApprovalRequestType.AttendanceRegularization
                                   : request.Type == typeof(ReimbursementClaim)
                                       ? ApprovalRequestType.ReimbursementClaim
                                       : ApprovalRequestType.Resignation;
            var scope = user.GetScope(ApprovalExecutionEngine.Permission(type));
            var overrideScope = user.GetScope(AppPermissions.ApprovalsOverride);
            var actor = user.EmployeeId;
            var branches = scope.AllowedBranchIds.ToArray();
            var departments = scope.AllowedDepartmentIds.ToArray();
            var overrideBranches = overrideScope.AllowedBranchIds.ToArray();
            var overrideDepartments = overrideScope.AllowedDepartmentIds.ToArray();
            Expression<Func<IApprovalRequest, bool>> pending = r
                => r.ApprovalRounds.Any(a => a.IsCurrent && a.Status == ApprovalRoundStatus.Pending);
            Expression<Func<IApprovalRequest, bool>> step = r
                => actor.HasValue &&
                   (r.EmployeeId != actor || scope.IsGlobal) &&
                   r.ApprovalRounds.Any(a
                       => a.IsCurrent &&
                          a.Status == ApprovalRoundStatus.Pending &&
                          a.Steps.Any(s => s.ApproverEmployeeId == actor &&
                                           s.Status == ApprovalStepStatus.Pending &&
                                           s.ApproverEmployee.Status == EmployeeStatus.Active));
            Expression<Func<IApprovalRequest, Guid?>> currentId = r => r.ApprovalRounds
                                                                        .Where(a => a.IsCurrent)
                                                                        .Select(a => (Guid?)a.Id).FirstOrDefault();
            Expression<Func<IApprovalRequest, ApprovalStepStatus?>> status = r => r.ApprovalRounds
                .Where(a => a.IsCurrent)
                .SelectMany(a => a.Steps)
                .Where(s => s.ApproverEmployeeId == actor)
                .Select(s => (ApprovalStepStatus?)s.Status)
                .FirstOrDefault();
            Expression<Func<IApprovalRequest, string?>> stepToken = r => r.ApprovalRounds
                                                                          .Where(a => a.IsCurrent)
                                                                          .SelectMany(a => a.Steps)
                                                                          .Where(s => s.ApproverEmployeeId == actor)
                                                                          .Select(s => s.xmin.ToString())
                                                                          .FirstOrDefault();
            var reports = Expression.Constant(false, typeof(bool)) as Expression;

            if (actor.HasValue)
            {
                Expression<Func<Employee, bool>> report = e => e.Supervisors.Any(s => s.SupervisorId == actor);
                reports =
                    new ParameterReplacerExpressionVisitor(
                        report.Parameters[0],
                        Expression.Property(request, "Employee")).Visit(report.Body);
            }

            Expression<Func<IApprovalRequest, bool>> admin = r
                => (scope.IsGlobal ||
                    branches.Contains(r.BranchId) ||
                    (r.DepartmentId.HasValue && departments.Contains(r.DepartmentId.Value))) &&
                   (overrideScope.IsGlobal ||
                    overrideBranches.Contains(r.BranchId) ||
                    (r.DepartmentId.HasValue && overrideDepartments.Contains(r.DepartmentId.Value)));
            var adminBody = Replace(admin);

            if (scope.AllowsDirectReportsOnly || overrideScope.AllowsDirectReportsOnly)
            {
                Expression<Func<IApprovalRequest, bool>> workflowAdmin = r
                    => scope.IsGlobal ||
                       branches.Contains(r.BranchId) ||
                       (r.DepartmentId.HasValue && departments.Contains(r.DepartmentId.Value));
                Expression<Func<IApprovalRequest, bool>> overrideAdmin = r
                    => overrideScope.IsGlobal ||
                       overrideBranches.Contains(r.BranchId) ||
                       (r.DepartmentId.HasValue && overrideDepartments.Contains(r.DepartmentId.Value));
                adminBody = Expression.AndAlso(
                    Expression.OrElse(
                        Replace(workflowAdmin),
                        Expression.AndAlso(Expression.Constant(scope.AllowsDirectReportsOnly), reports)),
                    Expression.OrElse(
                        Replace(overrideAdmin),
                        Expression.AndAlso(Expression.Constant(overrideScope.AllowsDirectReportsOnly), reports)));
            }

            Expression<Func<IApprovalRequest, bool>> selfAllowed = r => r.EmployeeId != actor || scope.IsGlobal;
            var overrideBody =
                Expression.AndAlso(Replace(pending), Expression.AndAlso(Replace(selfAllowed), adminBody));
            var approveBody = Replace(step);
            var additions = new Dictionary<string, Expression>
            {
                [nameof(ApprovalResponse.CanApprove)] = approveBody,
                [nameof(ApprovalResponse.CanReject)] = Replace(step),
                [nameof(ApprovalResponse.CanOverride)] = overrideBody,
                [nameof(ApprovalResponse.MyApprovalStepStatus)] = Replace(status),
                [nameof(ApprovalResponse.MyApprovalStepConcurrencyToken)] = Replace(stepToken),
                [nameof(ApprovalResponse.CurrentApprovalId)] = Replace(currentId),
                [nameof(ApprovalResponse.CapabilitiesLoaded)] = Expression.Constant(true)
            };

            return Expression.MemberInit(
                node.NewExpression,
                node.Bindings.Where(b => !additions.ContainsKey(b.Member.Name))
                    .Concat(additions.Select(p => Expression.Bind(node.Type.GetProperty(p.Key)!, p.Value))));

            Expression Replace(LambdaExpression expression)
                => new ParameterReplacerExpressionVisitor(expression.Parameters[0], request).Visit(expression.Body);
        }
    }

    private sealed class RequestParameterFinder : ExpressionVisitor
    {
        public ParameterExpression? Parameter { get; private set; }

        protected override Expression VisitParameter(ParameterExpression node)
        {
            if (typeof(IApprovalRequest).IsAssignableFrom(node.Type))
                Parameter ??= node;

            return node;
        }
    }
}