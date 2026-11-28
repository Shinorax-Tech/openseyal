using System.Data;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;
using Seyal.Domain.Services.Payroll;
using Seyal.Features.Payroll.Runs;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Payslips;

public class RegeneratePayslipRequest
{
    public Guid Id { get; set; }

    [FromHeader(HeaderName = "If-Match", IsRequired = true)]
    public string IfMatch { get; set; } = string.Empty;

    public FnfEmployeeDetailDto? FnfEmployeeDetails { get; set; }
}

public class RegeneratePayslipEndpoint(AppDbContext dbContext,
                                       IPayrollCalculationEngine payrollEngine,
                                       PayrollOvertimeContextLoader overtimeLoader,
                                       ICurrentUserService currentUser,
                                       PayslipAllocationService payslipAllocationService)
    : Endpoint<RegeneratePayslipRequest, PayslipResponse, RegeneratePayslipMapper>
{
    public override void Configure()
    {
        Post("{id}/regenerate");
        Group<PayslipGroup>();
        Definition.AnyPermission(AppPermissions.PayrollManage, AppPermissions.PayrollRun);
    }

    public override async Task HandleAsync(RegeneratePayslipRequest req, CancellationToken ct)
    {
        await using var settlementTransaction = await dbContext.Database.BeginTransactionAsync(
                                                    IsolationLevel.Serializable,
                                                    ct);
        var payslip = await dbContext.PaySlips.AuthorizeAnyScope(
                                         currentUser,
                                         [AppPermissions.PayrollManage, AppPermissions.PayrollRun])
                                     .Include(p => p.LineItems)
                                     .Include(p => p.Employee).ThenInclude(e => e.User)
                                     .Include(p => p.Employee).ThenInclude(e => e.Branch)
                                     .Include(p => p.Employee).ThenInclude(e => e.Department)
                                     .Include(p => p.PayrollRun) // Needed to know the RunType (Regular vs FNF)
                                     .FirstOrDefaultAsync(p => p.Id == req.Id, ct);

        if (payslip == null)
        {
            await Send.NotFoundAsync(ct);

            return;
        }

        var runType = payslip.PayrollRun?.PayrollType ?? PayrollRunType.Regular;

        await ResignationIntegrity.LockEmployeeAsync(
            dbContext,
            currentUser.OrganizationId!.Value,
            payslip.EmployeeId,
            ct);
        await dbContext.Entry(payslip).ReloadAsync(ct);

        if (payslip.Status != PayslipStatus.Draft)
        {
            throw new ApiException(
                409,
                $"Cannot regenerate a payslip that is {payslip.Status}. It must be in Draft status.");
        }

        dbContext.RequireVersion(payslip, req.IfMatch);

        var organizationId = currentUser.OrganizationId!.Value;
        var empId = payslip.EmployeeId;
        var periodStart = payslip.PayPeriodStart;
        var periodEnd = payslip.PayPeriodEnd;

        // Fetch Employee
        var employee = await dbContext.Employees
                                      .Include(e => e.User)
                                      .Include(e => e.BankDetails)
                                      .Include<Employee, WorkWeekProfile>(e => e.WorkWeekProfile).Include(e => e.Branch)
                                      .ThenInclude(b => b!.WorkWeekProfile).AsNoTracking()
                                      .FirstOrDefaultAsync(e => e.Id == empId, ct);

        if (employee == null)
            throw new ApiException(409, "Employee record missing.");

        SettlementNotice? settlementNotice = null;

        if (payslip.PayrollRun?.PayrollType == PayrollRunType.FullAndFinalSettlement)
        {
            settlementNotice = await ResignationSettlement.ResolveAsync(
                                   dbContext,
                                   empId,
                                   req.FnfEmployeeDetails?.RequiredNoticeDays ?? 0,
                                   req.FnfEmployeeDetails?.NoticeDaysServed ?? 0,
                                   ct,
                                   payslip.EmployeeSeparationId);
            payslip.EmployeeSeparationId = settlementNotice.Separation?.Id;
        }

        var schedules = dbContext.PaySchedules.AsNoTracking()
                                 .Where(p => p.OrganizationId == organizationId);
        var paySchedule = payslip.PayrollRun?.PayScheduleId is { } scheduleId
                              ? await schedules.IgnoreQueryFilters(["SoftDelete"])
                                               .SingleOrDefaultAsync(p => p.Id == scheduleId, ct)
                              : await schedules.OrderBy(p => p.CreatedAt).ThenBy(p => p.Id)
                                               .FirstOrDefaultAsync(ct);

        if (paySchedule == null)
            throw new ApiException(409, "The Pay Schedule for this payslip is unavailable.");

        // Fetch Master Salary
        var salaries = await dbContext.Salaries
                                      .Include(s => s.Earnings).ThenInclude(e => e.EarningComponent)
                                      .Include(s => s.Deductions).ThenInclude(d => d.DeductionComponent)
                                      .Where(s => s.EmployeeId == empId &&
                                                  s.EffectiveFrom <= periodEnd &&
                                                  (s.EffectiveTo == null || s.EffectiveTo >= periodStart))
                                      .OrderByDescending(s => s.EffectiveFrom)
                                      .AsNoTracking()
                                      .ToListAsync(ct);

        if (salaries.Count == 0)
            throw new ApiException(409, "No active salary configuration found for this period.");

        // Fetch the organization's active catalog for retroactive revision calculations.
        var activeEarningConfigs = await dbContext.EarningComponents.AsNoTracking()
                                                  .Where(c => c.OrganizationId == organizationId &&
                                                              c.Status == ComponentStatus.Active)
                                                  .ToListAsync(ct);
        var activeDeductionConfigs = await dbContext.DeductionComponents
                                                    .AsNoTracking()
                                                    .Where(c => c.OrganizationId == organizationId &&
                                                                c.Status == ComponentStatus.Active)
                                                    .ToListAsync(ct);

        // Fetch Statutory Configs
        var epfConfig = await dbContext.EpfConfigurations.AsNoTracking()
                                       .FirstOrDefaultAsync(
                                           c => c.OrganizationId == organizationId && c.IsActive,
                                           ct);
        var esiConfig = await dbContext.EsiConfigurations.AsNoTracking()
                                       .FirstOrDefaultAsync(
                                           c => c.OrganizationId == organizationId && c.IsActive,
                                           ct);
        var ptConfig = await dbContext.ProfessionalTaxConfigurations.Include(p => p.Slabs)
                                      .AsNoTracking()
                                      .FirstOrDefaultAsync(
                                          c => c.OrganizationId == organizationId && c.IsProfessionalTaxSupported,
                                          ct);
        var lwfConfig = await dbContext.LabourWelfareFundConfigurations.AsNoTracking()
                                       .FirstOrDefaultAsync(
                                           c => c.OrganizationId == organizationId &&
                                                c.Status == ComponentStatus.Active,
                                           ct);

        // Fetch Taxes / POI
        var taxDeclaration = await dbContext.InvestmentDeclarations
                                            .Include(d => d.Items)
                                            .AsNoTracking()
                                            .FirstOrDefaultAsync(
                                                d => d.EmployeeId == empId &&
                                                     (d.Status == InvestmentDeclarationStatus.Submitted ||
                                                      d.Status == InvestmentDeclarationStatus.Reviewed),
                                                ct);

        // Fetch Approved Reimbursement Claims
        var approvedClaims = await dbContext.ReimbursementClaims
                                            .Include(c => c.ReimbursementComponent)
                                            .Where(c => c.EmployeeId == empId &&
                                                        c.Status == RequestStatus.Approved &&
                                                        c.ClaimDate >= periodStart &&
                                                        c.ClaimDate <= periodEnd)
                                            .AsNoTracking()
                                            .ToListAsync(ct);

        // Fetch Variables (Time, Leave, Deductions, Adjustments)
        var unpaidLeaves = await dbContext.LeaveRequests
                                          .Where(l => l.EmployeeId == empId &&
                                                      l.Status == RequestStatus.Approved &&
                                                      l.Type == LeaveType.Unpaid &&
                                                      l.StartDate <= periodEnd &&
                                                      l.EndDate >= periodStart)
                                          .AsNoTracking()
                                          .ToListAsync(ct);

        var manualDeductions = await dbContext.PayDeductions
                                              .Where(d => d.EmployeeId == empId &&
                                                          !d.IsRevoked &&
                                                          d.Date >= periodStart &&
                                                          d.Date <= periodEnd)
                                              .AsNoTracking()
                                              .ToListAsync(ct);

        var adjustments = await dbContext.PayrollAdjustments.Include(a => a.EarningComponent)
                                         .Include(a => a.DeductionComponent)
                                         .Where(a => a.EmployeeId == empId &&
                                                     a.PayPeriodStart == periodStart &&
                                                     a.PayPeriodEnd == periodEnd)
                                         .AsNoTracking()
                                         .ToListAsync(ct);

        var revisionArrears = await SalaryRevisionArrearsLoader.LoadAsync(
                                  dbContext,
                                  organizationId,
                                  [empId],
                                  periodStart,
                                  periodEnd,
                                  payslip.PayrollRun?.PayDate ?? periodEnd,
                                  runType,
                                  payslip.Id,
                                  ct);

        // Fetch Last Finalized Payslip for YTD/ESI continuation
        var lastPayslip = await dbContext.PaySlips
                                         .Include(p => p.LineItems)
                                         .Where(p => p.EmployeeId == empId &&
                                                     (p.Status == PayslipStatus.Generated ||
                                                      p.Status == PayslipStatus.Paid) &&
                                                     p.PayPeriodEnd < periodStart)
                                         .OrderByDescending(p => p.PayPeriodEnd)
                                         .AsNoTracking()
                                         .FirstOrDefaultAsync(ct);

        // Process Days/LOP
        var actualDays = paySchedule.WorkingDaysCalculationType == WorkingDaysCalculationType.FixedWorkingDaysPerMonth
                             ? paySchedule.FixedWorkingDays ?? 30
                             : DateTime.DaysInMonth(periodEnd.Year, periodEnd.Month);

        var lopDays = unpaidLeaves.Sum(l => l.TotalDays) + manualDeductions.Sum(d => d.Days);

        var startBoundary = periodStart > employee.JoinedAt ? periodStart : employee.JoinedAt;
        var endBoundary = employee.ExitDate.HasValue && employee.ExitDate.Value < periodEnd
                              ? employee.ExitDate.Value
                              : periodEnd;
        var expectedActiveDays = endBoundary.DayNumber - startBoundary.DayNumber + 1;
        if (expectedActiveDays < 0)
            expectedActiveDays = 0;

        employee.AssignmentDateOverride = endBoundary;
        var leaveSnapshot = await dbContext.OrganizationLeaveEncashmentSnapshots
                                           .AsNoTracking()
                                           .SingleOrDefaultAsync(s => s.PaySlipId == payslip.Id, ct);
        var cashouts = await dbContext.StatutoryLeaveCashouts.AsNoTracking()
                                      .Where(c => c.PaySlipId == payslip.Id &&
                                                  c.State ==
                                                  StatutoryLeaveCashoutState.Attached)
                                      .ToListAsync(ct);
        var ctx = new PayrollCalculationContext
        {
            RunType = payslip.PayrollRun?.PayrollType ?? PayrollRunType.Regular,
            PayPeriodStart = periodStart,
            PayPeriodEnd = periodEnd,
            PaySchedule = paySchedule,
            Employee = employee,
            ActiveSalary = salaries.First(),
            SalaryRevisionArrears = revisionArrears[empId],
            ActiveEarningConfigs = activeEarningConfigs,
            ActiveDeductionConfigs = activeDeductionConfigs,
            EpfConfig = epfConfig,
            EsiConfig = esiConfig,
            PtConfig = ptConfig,
            LwfConfig = lwfConfig,
            LastFinalizedPayslip = lastPayslip,
            ActiveTaxDeclaration = taxDeclaration,
            ApprovedClaims = approvedClaims,
            Adjustments = adjustments,
            ActualDaysInMonth = actualDays,
            OvertimeDays = payslip.PayrollRun?.PayrollType == PayrollRunType.OffCycle
                               ? []
                               : await overtimeLoader.LoadAsync([empId], periodStart, periodEnd, ct),
            TotalLopDays = lopDays,
            PaidDays = Math.Max(0m, expectedActiveDays - lopDays),
            StatutoryLeaveCashouts = cashouts,
            FnfActiveLeaveBalance = leaveSnapshot?.Days ??
                                    (cashouts.Count > 0 ? 0m : req.FnfEmployeeDetails?.ActiveLeaveBalance),
            FnfEncashmentSnapshot = leaveSnapshot == null
                                        ? null
                                        : new(
                                            leaveSnapshot.PayoutAmount,
                                            leaveSnapshot.PayoutAmount - leaveSnapshot.TaxableAmount,
                                            leaveSnapshot.TaxableAmount),
            FnfRequiredNoticeDays = settlementNotice?.RequiredDays ?? req.FnfEmployeeDetails?.RequiredNoticeDays,
            FnfNoticeDaysServed = settlementNotice?.ServedDays ?? req.FnfEmployeeDetails?.NoticeDaysServed
        };

        // Recalculate
        var newSlip = payrollEngine.GenerateDraftPaySlip(ctx);

        // Wipe old line items explicitly to prevent orphan accumulation
        dbContext.PaySlipLineItems.RemoveRange(payslip.LineItems);

        // Map fresh calculations over the existing entity keeping the ID stable
        Map.UpdateEntity(payslip, newSlip);

        payslip.LineItems = newSlip.LineItems;

        // Relink fresh line items to the existing payslip ID
        foreach (var li in newSlip.LineItems)
        {
            li.OrganizationId = organizationId;
            li.PaySlipId = payslip.Id;
            dbContext.PaySlipLineItems.Add(li);
        }

        await payslipAllocationService.ReplaceDraftAsync(payslip, employee, ct);

        await dbContext.SaveChangesAsync(ct);

        await settlementTransaction.CommitAsync(ct);
        var response = Map.FromEntity(payslip);
        response.Currency = await dbContext.Branches.Where(b => b.Id == payslip.BranchId)
                                           .Select(b => b.Currency).FirstOrDefaultAsync(ct) ??
                            CurrencyCode.XXX;
        response.SalaryEffectiveFrom = await dbContext.Salaries.Where(s => s.Id == payslip.SalaryId)
                                                      .Select(s => s.EffectiveFrom).SingleAsync(ct);
        response.BankName = payslip.BankDetailId.HasValue
                                ? await dbContext.BankDetails.Where(b => b.Id == payslip.BankDetailId.Value)
                                                 .Select(b => b.BankName).FirstOrDefaultAsync(ct)
                                : null;

        if (payslip.PayrollRunId.HasValue)
        {
            response.PayrollRunPeriodStart = payslip.PayPeriodStart;
            response.PayrollRunPeriodEnd = payslip.PayPeriodEnd;
        }
        await Send.OkAsync(response, ct);
    }
}

public sealed class RegeneratePayslipMapper : Mapper<RegeneratePayslipRequest, PayslipResponse, PaySlip>
{
    public void UpdateEntity(PaySlip payslip, PaySlip newSlip)
    {
        payslip.SalaryId = newSlip.SalaryId;
        payslip.BankDetailId = newSlip.BankDetailId;
        payslip.AppliedDivisor = newSlip.AppliedDivisor;
        payslip.TotalLopDays = newSlip.TotalLopDays;
        payslip.GrossPay = newSlip.GrossPay;
        payslip.TotalDeductions = newSlip.TotalDeductions;
        payslip.NetPay = newSlip.NetPay;
    }

    public override PayslipResponse FromEntity(PaySlip e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id, PayrollRunId = e.PayrollRunId, EmployeeId = e.EmployeeId,
            EmployeeCode = e.Employee.EmployeeCode,
            EmployeeName = e.Employee.User is { } user ? user.FirstName + " " + user.LastName : string.Empty,
            BranchId = e.BranchId,
            BranchName = e.BranchName,
            DepartmentId = e.DepartmentId,
            DepartmentName = e.DepartmentName,
            SalaryId = e.SalaryId, BankDetailId = e.BankDetailId,
            PayrollRunPeriodStart = e.PayrollRunId.HasValue ? e.PayPeriodStart : null,
            PayrollRunPeriodEnd = e.PayrollRunId.HasValue ? e.PayPeriodEnd : null,
            PayPeriodStart = e.PayPeriodStart, PayPeriodEnd = e.PayPeriodEnd,
            Status = e.Status, AppliedDivisor = e.AppliedDivisor, TotalLopDays = e.TotalLopDays,
            GrossPay = e.GrossPay, TotalDeductions = e.TotalDeductions, NetPay = e.NetPay,
            LineItems = e.LineItems.Select(li => new PayslipLineItemDto
            {
                DeletedAt = li.DeletedAt,
                Id = li.Id, ReferenceComponentId = li.ReferenceComponentId,
                ComponentName = li.ComponentName, ComponentType = li.ComponentType,
                Amount = li.Amount, IsArrears = li.IsArrears, YtdAmount = li.YtdAmount
            }).ToList(),
            ConcurrencyToken = e.xmin.ToString()
        };
}