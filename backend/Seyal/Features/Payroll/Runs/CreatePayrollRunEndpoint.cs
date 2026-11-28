using System.Data;
using FluentValidation;
using Seyal.Data;
using Seyal.Domain.Constants;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Entities.Statutory;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Domain.Services.Payroll;
using Seyal.Infrastructure.Authentication;

namespace Seyal.Features.Payroll.Runs;

public class FnfEmployeeDetailDto
{
    public Guid EmployeeId { get; set; }
    public int RequiredNoticeDays { get; set; }
    public int NoticeDaysServed { get; set; }
    public decimal ActiveLeaveBalance { get; set; }
}

/// <summary>An approved statutory leave cashout and the version reviewed for payroll.</summary>
public sealed record StatutoryLeaveCashoutAttachment(Guid Id, string IfMatch);

public class CreatePayrollRunRequest
{
    public Guid BranchId { get; set; }

    /// <summary>Required when the organization has multiple active pay schedules.</summary>
    public Guid? PayScheduleId { get; set; }

    public PayrollRunType RunType { get; set; } = PayrollRunType.Regular;
    public DateOnly PayPeriodStart { get; set; }
    public DateOnly PayPeriodEnd { get; set; }
    public DateOnly PayDate { get; set; }

    // Only used when RunType == FullAndFinalSettlement
    public List<FnfEmployeeDetailDto> FnfEmployeeDetails { get; set; } = [];
    public List<StatutoryLeaveCashoutAttachment> StatutoryLeaveCashouts { get; set; } = [];
}

public class FnfEmployeeDetailValidator : Validator<FnfEmployeeDetailDto>
{
    public FnfEmployeeDetailValidator()
    {
        RuleFor(x => x.EmployeeId).NotEmpty();
        RuleFor(x => x.RequiredNoticeDays).GreaterThanOrEqualTo(0);
        RuleFor(x => x.NoticeDaysServed).GreaterThanOrEqualTo(0);
        RuleFor(x => x.ActiveLeaveBalance).GreaterThanOrEqualTo(0);
    }
}

public class CreatePayrollRunValidator : Validator<CreatePayrollRunRequest>
{
    public CreatePayrollRunValidator()
    {
        RuleFor(x => x.BranchId).NotEmpty();
        RuleFor(x => x.RunType).IsInEnum();
        RuleFor(x => x.StatutoryLeaveCashouts).Cascade(CascadeMode.Stop).NotNull().Must(items => items.Count <= 500 &&
            items.All(item => item.Id != Guid.Empty && !string.IsNullOrWhiteSpace(item.IfMatch)) &&
            items.Select(item => item.Id).Distinct().Count() == items.Count);
        RuleFor(x => x.PayPeriodStart).LessThanOrEqualTo(x => x.PayPeriodEnd)
                                      .WithMessage("PayPeriodStart must be before or equal to PayPeriodEnd.");
        RuleFor(x => x.PayDate).GreaterThanOrEqualTo(x => x.PayPeriodEnd)
                               .WithMessage("PayDate usually cannot be before the PayPeriodEnd.");

        RuleFor(x => x.FnfEmployeeDetails)
            .NotEmpty().When(x => x.RunType == PayrollRunType.FullAndFinalSettlement)
            .WithMessage("FNF details are required when processing a Full and Final Settlement run.");

        RuleForEach(x => x.FnfEmployeeDetails)
            .SetValidator(new FnfEmployeeDetailValidator())
            .When(x => x.RunType == PayrollRunType.FullAndFinalSettlement);
    }
}

public class CreatePayrollRunEndpoint(AppDbContext dbContext,
                                      ICurrentUserService currentUser,
                                      IPayrollCalculationEngine payrollEngine,
                                      PayrollOvertimeContextLoader overtimeLoader,
                                      PayslipAllocationService payslipAllocationService,
                                      OrganizationLeaveEncashment organizationLeaveEncashment,
                                      IEmployeeAssignmentService assignments,
                                      EarnedLeaveCoverageResolver coverageResolver)
    : Endpoint<CreatePayrollRunRequest, PayrollRunResponse, CreatePayrollRunMapper>
{
    public override void Configure()
    {
        Post("");
        Group<PayrollRunGroup>();
        Definition.RequirePermission(AppPermissions.PayrollRun);
        ClaimsAll("seyal_user_id", "organization_id");
    }

    public override async Task HandleAsync(CreatePayrollRunRequest req, CancellationToken ct)
    {
        var organizationId = currentUser.OrganizationId!.Value;
        currentUser.EnsureScope(AppPermissions.PayrollRun, req.BranchId);

        if (!await dbContext.Branches.AnyAsync(b => b.Id == req.BranchId, ct))
            throw new ApiException(400, "Invalid payroll branch.");

        await using var transaction = await dbContext.Database.BeginTransactionAsync(
                                          req.RunType == PayrollRunType.FullAndFinalSettlement
                                              ? IsolationLevel.ReadCommitted
                                              : IsolationLevel.Serializable,
                                          ct);

        if (req.RunType == PayrollRunType.FullAndFinalSettlement)
        {
            if (req.FnfEmployeeDetails.Select(f => f.EmployeeId).Distinct().Count() != req.FnfEmployeeDetails.Count)
                throw new ApiException(400, "FNF employees must be unique.");

            foreach (var employeeId in req.FnfEmployeeDetails.Select(f => f.EmployeeId).Order())
                await ResignationIntegrity.LockEmployeeAsync(dbContext, organizationId, employeeId, ct);
        }

        var attachments = req.StatutoryLeaveCashouts.ToDictionary(item => item.Id, item => item.IfMatch);
        var cashoutIds = attachments.Keys.ToArray();
        var cashouts = await dbContext.StatutoryLeaveCashouts.AuthorizeScope(currentUser, AppPermissions.PayrollRun)
                                      .Where(c => cashoutIds.Contains(c.Id) && c.BranchId == req.BranchId)
                                      .Include(c => c.Coverage)
                                      .OrderBy(c => c.EmployeeId).ToListAsync(ct);

        if (cashouts.Count != attachments.Count)
            throw new ApiException(400, "One or more statutory leave cashouts are outside this payroll branch.");

        foreach (var cashout in cashouts)
        {
            if (req.RunType != PayrollRunType.FullAndFinalSettlement)
                await assignments.LockAsync(organizationId, cashout.EmployeeId, ct);

            await dbContext.Entry(cashout).ReloadAsync(ct);
            dbContext.RequireVersion(cashout, attachments[cashout.Id]);
            var separation = cashout.Kind == StatutoryLeaveCashoutKind.Separation;

            if (cashout.State != StatutoryLeaveCashoutState.Approved ||
                cashout.BranchId != req.BranchId ||
                cashout.AsOf > req.PayDate ||
                (separation
                     ? req.RunType != PayrollRunType.FullAndFinalSettlement
                     : req.RunType != PayrollRunType.Regular))
                throw new ApiException(409, "The statutory leave cashout cannot be attached to this payroll run.");

            await StatutoryLeaveCashoutAccounting.ValidateSeparationReservationAsync(dbContext, cashout, ct);
        }

        // Validation: Prevent overlapping regular runs
        if (req.RunType == PayrollRunType.Regular)
        {
            var overlapExists = await dbContext.PayrollRuns.AuthorizeScope(
                                                   currentUser,
                                                   AppPermissions.PayrollRun)
                                               .AnyAsync(
                                                   r => r.OrganizationId == organizationId &&
                                                        r.BranchId == req.BranchId &&
                                                        r.Status != PayrollRunStatus.Cancelled &&
                                                        r.PayrollType == PayrollRunType.Regular &&
                                                        req.PayPeriodStart <= r.PayPeriodEnd &&
                                                        req.PayPeriodEnd >= r.PayPeriodStart,
                                                   ct);

            if (overlapExists)
            {
                throw new ApiException(
                    400,
                    "A non-cancelled Regular payroll run already exists for a period overlapping the requested dates.");
            }
        }

        var schedules = dbContext.PaySchedules.AsNoTracking()
                                 .Where(p => p.OrganizationId == organizationId);
        var matchingSchedules = await schedules
                                      .Where(p => req.PayScheduleId == null || p.Id == req.PayScheduleId)
                                      .Take(2)
                                      .ToListAsync(ct);

        if (matchingSchedules.Count == 0)
        {
            throw new ApiException(
                400,
                req.PayScheduleId.HasValue
                    ? "The selected Pay Schedule is unavailable."
                    : "No Pay Schedule configured for this organization. Please configure one before running payroll.");
        }

        if (matchingSchedules.Count > 1)
            throw new ApiException(400, "PayScheduleId is required when multiple Pay Schedules are configured.");

        var paySchedule = matchingSchedules[0];

        // Fetch Eligible Employees
        var employeeQuery = dbContext.Employees.Include(e => e.User)
                                     .Include(e => e.BankDetails)
                                     .Where(e => e.OrganizationId == organizationId &&
                                                 e.JoinedAt <= req.PayPeriodEnd);

        if (req.RunType == PayrollRunType.FullAndFinalSettlement)
        {
            var fnfIds = req.FnfEmployeeDetails.Select(f => f.EmployeeId).ToList();
            employeeQuery = employeeQuery.Where(e => fnfIds.Contains(e.Id) && e.ExitDate != null);
        }
        else
            employeeQuery = employeeQuery.Where(e => e.ExitDate == null || e.ExitDate >= req.PayPeriodStart);

        employeeQuery = employeeQuery.Where(e => e.Assignments.Any(a => a.CancelledAt == null &&
                                                                        a.BranchId == req.BranchId &&
                                                                        a.EffectiveFrom <=
                                                                        (e.ExitDate.HasValue &&
                                                                         e.ExitDate < req.PayPeriodEnd
                                                                             ? e.ExitDate.Value
                                                                             : req.PayPeriodEnd) &&
                                                                        (a.EffectiveTo == null ||
                                                                         a.EffectiveTo >
                                                                         (e.ExitDate.HasValue &&
                                                                          e.ExitDate < req.PayPeriodEnd
                                                                              ? e.ExitDate.Value
                                                                              : req.PayPeriodEnd))));
        var employees = await employeeQuery.ToListAsync(ct);

        var cashoutsByEmployee = cashouts.ToLookup(c => c.EmployeeId);

        if (cashouts.Any(c => employees.All(e => e.Id != c.EmployeeId)))
            throw new ApiException(409, "Every statutory leave cashout must have an eligible employee in this run.");

        var settlementNotices = new Dictionary<Guid, SettlementNotice>();

        if (req.RunType == PayrollRunType.FullAndFinalSettlement)
        {
            if (employees.Count != req.FnfEmployeeDetails.Count)
            {
                throw new ApiException(
                    409,
                    "Every FNF employee must have an exit date and assignment in the payroll branch.");
            }

            foreach (var employee in employees)
            {
                var detail = req.FnfEmployeeDetails.Single(f => f.EmployeeId == employee.Id);
                var exit = employee.ExitDate!.Value;
                var exitAssignment = await assignments.ResolveAsync(organizationId, employee.Id, exit, ct);
                var coverage = exitAssignment == null
                                   ? null
                                   : await coverageResolver.ResolveEmployeeAsync(exitAssignment, exit, ct);
                var expectedSources = (await dbContext.StatutoryLeaveLots
                                                      .Where(l => l.EmployeeId == employee.Id &&
                                                                  l.AvailableFrom <= exit &&
                                                                  (l.RemainingDays > 0m || l.PayableDays > 0m))
                                                      .Select(l => l.SourceRegime ?? l.Coverage.Regime).Distinct()
                                                      .ToListAsync(ct)).ToHashSet();

                if (coverage?.Regime == EarnedLeaveRegime.Combined)
                {
                    expectedSources.Add(EarnedLeaveRegime.OshCode);
                    expectedSources.Add(EarnedLeaveRegime.TamilNaduShops);
                }
                else if (coverage?.Regime is EarnedLeaveRegime.OshCode or EarnedLeaveRegime.TamilNaduShops)
                    expectedSources.Add(coverage.Regime);

                if (expectedSources.Count > 0)
                {
                    var quotes = cashoutsByEmployee[employee.Id].ToArray();

                    if (quotes.Length != expectedSources.Count ||
                        quotes.Any(q => q.AsOf != exit) ||
                        !expectedSources.SetEquals(quotes.Select(q => q.SourceRegime ?? q.Coverage.Regime)))
                    {
                        throw new ApiException(
                            409,
                            "Attach an approved statutory assessment for every source covering the exit.");
                    }
                }
                var notice = await ResignationSettlement.ResolveAsync(
                                 dbContext,
                                 employee.Id,
                                 detail.RequiredNoticeDays,
                                 detail.NoticeDaysServed,
                                 ct);

                if (notice.Separation != null &&
                    await dbContext.PaySlips.AnyAsync(
                        p => p.EmployeeSeparationId == notice.Separation.Id && p.Status != PayslipStatus.Cancelled,
                        ct))
                    throw new ApiException(409, "An active settlement already exists for this separation.");

                settlementNotices[employee.Id] = notice;
            }
        }

        foreach (var employee in employees)
        {
            employee.AssignmentDateOverride = employee.ExitDate.HasValue && employee.ExitDate < req.PayPeriodEnd
                                                  ? employee.ExitDate.Value
                                                  : req.PayPeriodEnd;
        }
        var eligibleIds = employees.Select(e => e.Id).ToArray();

        if (await dbContext.PaySlips.AnyAsync(
                p => eligibleIds.Contains(p.EmployeeId) &&
                     p.Status != PayslipStatus.Cancelled &&
                     p.PayrollRun != null &&
                     p.PayrollRun.PayrollType == req.RunType &&
                     p.PayPeriodStart <= req.PayPeriodEnd &&
                     p.PayPeriodEnd >= req.PayPeriodStart,
                ct))
            throw new ApiException(409, "An employee already has an active payslip covering this period.");

        // Deferral Logic
        if (paySchedule is { MidMonthJoinBehavior: MidMonthJoinBehavior.DeferToNextCycle, DeferralCutoffDay: not null })
        {
            employees.RemoveAll(e =>
            {
                var joined = e.JoinedAt;

                if (joined >= req.PayPeriodStart && joined <= req.PayPeriodEnd)
                {
                    var cutoffDateMonth = req.PayPeriodEnd.Day >= paySchedule.DeferralCutoffDay.Value
                                              ? req.PayPeriodEnd.Month
                                              : req.PayPeriodStart.Month;

                    var cutoffDateYear = req.PayPeriodEnd.Day >= paySchedule.DeferralCutoffDay.Value
                                             ? req.PayPeriodEnd.Year
                                             : req.PayPeriodStart.Year;

                    var actualCutoffDay = Math.Min(
                        paySchedule.DeferralCutoffDay.Value,
                        DateTime.DaysInMonth(cutoffDateYear, cutoffDateMonth));
                    var cutoffDate = new DateOnly(cutoffDateYear, cutoffDateMonth, actualCutoffDay);

                    if (joined > cutoffDate)
                        return true;
                }

                return false;
            });
        }

        if (employees.Count == 0)
            throw new ApiException(400, "No eligible active (or FNF) employees found for the specified pay period.");

        var employeeIds = employees.Select(e => e.Id).ToList();
        var overtimeDays = req.RunType == PayrollRunType.OffCycle
                               ? []
                               : await overtimeLoader.LoadAsync(employeeIds, req.PayPeriodStart, req.PayPeriodEnd, ct);

        // Fetch Master Payroll Data
        var salaries = await dbContext.Salaries
                                      .Include(s => s.Earnings).ThenInclude(e => e.EarningComponent)
                                      .Include(s => s.Deductions).ThenInclude(d => d.DeductionComponent)
                                      .Where(s => s.OrganizationId == organizationId &&
                                                  employeeIds.Contains(s.EmployeeId) &&
                                                  s.EffectiveFrom <= req.PayPeriodEnd &&
                                                  (s.EffectiveTo == null || s.EffectiveTo >= req.PayPeriodStart))
                                      .ToListAsync(ct);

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
                                      .AsNoTracking<ProfessionalTaxConfiguration>()
                                      .FirstOrDefaultAsync(
                                          c => c.OrganizationId == organizationId && c.IsProfessionalTaxSupported,
                                          ct);
        var lwfConfig = await dbContext.LabourWelfareFundConfigurations.AsNoTracking()
                                       .FirstOrDefaultAsync(
                                           c => c.OrganizationId == organizationId &&
                                                c.Status == ComponentStatus.Active,
                                           ct);

        // Fetch Taxes / POI
        var taxDeclarations = await dbContext.InvestmentDeclarations
                                             .Include(d => d.Items)
                                             .Where(d => d.OrganizationId == organizationId &&
                                                         employeeIds.Contains(d.EmployeeId) &&
                                                         (d.Status == InvestmentDeclarationStatus.Submitted ||
                                                          d.Status == InvestmentDeclarationStatus.Reviewed))
                                             .ToListAsync(ct);

        // Fetch Approved Reimbursement Claims
        var approvedClaims = await dbContext.ReimbursementClaims
                                            .Include(c => c.ReimbursementComponent)
                                            .Where(c => c.OrganizationId == organizationId &&
                                                        employeeIds.Contains(c.EmployeeId) &&
                                                        c.Status == RequestStatus.Approved &&
                                                        c.ClaimDate >= req.PayPeriodStart &&
                                                        c.ClaimDate <= req.PayPeriodEnd)
                                            .ToListAsync(ct);

        // Fetch Adjustments, Deductions, Leaves
        var unpaidLeaves = await dbContext.LeaveRequests
                                          .Where(l => l.OrganizationId == organizationId &&
                                                      employeeIds.Contains(l.EmployeeId) &&
                                                      l.Status == RequestStatus.Approved &&
                                                      l.Type == LeaveType.Unpaid &&
                                                      l.StartDate <= req.PayPeriodEnd &&
                                                      l.EndDate >= req.PayPeriodStart)
                                          .ToListAsync(ct);

        var manualDeductions = await dbContext.PayDeductions
                                              .Where(d => d.OrganizationId == organizationId &&
                                                          employeeIds.Contains(d.EmployeeId) &&
                                                          !d.IsRevoked &&
                                                          d.Date >= req.PayPeriodStart &&
                                                          d.Date <= req.PayPeriodEnd)
                                              .ToListAsync(ct);

        var adjustments = await dbContext.PayrollAdjustments.Include(a => a.EarningComponent)
                                         .Include(a => a.DeductionComponent)
                                         .Where(a => a.OrganizationId == organizationId &&
                                                     employeeIds.Contains(a.EmployeeId) &&
                                                     a.PayPeriodStart == req.PayPeriodStart &&
                                                     a.PayPeriodEnd == req.PayPeriodEnd)
                                         .ToListAsync(ct);

        var revisionArrears = await SalaryRevisionArrearsLoader.LoadAsync(
                                  dbContext,
                                  organizationId,
                                  employeeIds,
                                  req.PayPeriodStart,
                                  req.PayPeriodEnd,
                                  req.PayDate,
                                  req.RunType,
                                  null,
                                  ct);

        // Fetch Last Finalized Payslips for YTD/ESI continuation
        var lastPayslips = await dbContext.PaySlips
                                          .Include(p => p.LineItems)
                                          .Where(p => p.OrganizationId == organizationId &&
                                                      (p.Status == PayslipStatus.Generated ||
                                                       p.Status == PayslipStatus.Paid) &&
                                                      p.PayPeriodEnd < req.PayPeriodStart)
                                          .OrderByDescending(p => p.PayPeriodEnd)
                                          .ToListAsync(ct);

        var latestPayslipMap = lastPayslips
                               .GroupBy(p => p.EmployeeId)
                               .ToDictionary(g => g.Key, g => g.First());

        // Generate Run
        var newRun = Map.ToEntity(req, organizationId);
        newRun.PayScheduleId = paySchedule.Id;

        var errors = new List<string>();

        foreach (var emp in employees)
        {
            var empSalaries = salaries.Where(s => s.EmployeeId == emp.Id).OrderByDescending(s => s.EffectiveFrom)
                                      .ToList();

            if (empSalaries.Count == 0)
            {
                errors.Add($"No active salary configuration found for Employee {emp.User.Email} in this period.");

                continue;
            }

            var actualDays = paySchedule.WorkingDaysCalculationType ==
                             WorkingDaysCalculationType.FixedWorkingDaysPerMonth
                                 ? paySchedule.FixedWorkingDays ?? 30
                                 : DateTime.DaysInMonth(req.PayPeriodEnd.Year, req.PayPeriodEnd.Month);

            // Calculate LOP (Unpaid Leaves + Manual Deductions)
            var empLeaves = unpaidLeaves.Where(l => l.EmployeeId == emp.Id).Sum(l => l.TotalDays);
            var empManualDeds = manualDeductions.Where(d => d.EmployeeId == emp.Id).Sum(d => d.Days);
            var lopDays = empLeaves + empManualDeds;
            var fnfDetails = req.RunType == PayrollRunType.FullAndFinalSettlement
                                 ? req.FnfEmployeeDetails.FirstOrDefault(f => f.EmployeeId == emp.Id)
                                 : null;

            var leaveSnapshot = req.RunType == PayrollRunType.FullAndFinalSettlement
                                    ? await organizationLeaveEncashment.ReserveAsync(emp, ct)
                                    : null;

            var startBoundary = req.PayPeriodStart > emp.JoinedAt ? req.PayPeriodStart : emp.JoinedAt;
            var endBoundary = emp.ExitDate.HasValue && emp.ExitDate.Value < req.PayPeriodEnd
                                  ? emp.ExitDate.Value
                                  : req.PayPeriodEnd;
            var expectedActiveDays = endBoundary.DayNumber - startBoundary.DayNumber + 1;
            if (expectedActiveDays < 0)
                expectedActiveDays = 0;

            var ctx = new PayrollCalculationContext
            {
                RunType = req.RunType,
                PayPeriodStart = req.PayPeriodStart,
                PayPeriodEnd = req.PayPeriodEnd,
                PaySchedule = paySchedule,
                Employee = emp,
                ActiveSalary = empSalaries.First(),
                SalaryRevisionArrears = revisionArrears[emp.Id],
                ActiveEarningConfigs = activeEarningConfigs,
                ActiveDeductionConfigs = activeDeductionConfigs,
                EpfConfig = epfConfig,
                EsiConfig = esiConfig,
                PtConfig = ptConfig,
                LwfConfig = lwfConfig,
                LastFinalizedPayslip = latestPayslipMap.GetValueOrDefault(emp.Id),
                ActiveTaxDeclaration = taxDeclarations.FirstOrDefault(t => t.EmployeeId == emp.Id),
                ApprovedClaims = approvedClaims.Where(c => c.EmployeeId == emp.Id).ToList(),
                Adjustments = adjustments.Where(a => a.EmployeeId == emp.Id).ToList(),
                ActualDaysInMonth = actualDays,
                OvertimeDays = overtimeDays.Where(d => d.EmployeeId == emp.Id).ToList(),
                TotalLopDays = lopDays,
                PaidDays = Math.Max(0m, expectedActiveDays - lopDays),
                StatutoryLeaveCashouts = cashoutsByEmployee[emp.Id].ToArray(),
                FnfActiveLeaveBalance = leaveSnapshot?.Days ??
                                        (cashoutsByEmployee.Contains(emp.Id) ? 0m : fnfDetails?.ActiveLeaveBalance),
                FnfRequiredNoticeDays = settlementNotices.GetValueOrDefault(emp.Id)?.RequiredDays ??
                                        fnfDetails?.RequiredNoticeDays,
                FnfNoticeDaysServed = settlementNotices.GetValueOrDefault(emp.Id)?.ServedDays ??
                                      fnfDetails?.NoticeDaysServed,
                DeferredArrearsDays =
                    CalculateDeferredArrearsDays(emp, req.PayPeriodStart, paySchedule)
            };

            try
            {
                var slip = payrollEngine.GenerateDraftPaySlip(ctx);
                slip.OrganizationId = organizationId;
                slip.EmployeeSeparationId = settlementNotices.GetValueOrDefault(emp.Id)?.Separation?.Id;

                if (leaveSnapshot != null)
                {
                    if (leaveSnapshot.Days > 0m && ctx.CalculatedEncashment is not { PayoutAmount: > 0m })
                        throw new ApiException(409, "A positive payroll wage basis is required for leave encashment.");

                    leaveSnapshot.PaySlipId = slip.Id;
                    leaveSnapshot.MonthlyBasic = ctx.EncashmentMonthlyBasic;
                    leaveSnapshot.PayoutAmount = ctx.CalculatedEncashment?.PayoutAmount ?? 0m;
                    leaveSnapshot.TaxableAmount = ctx.CalculatedEncashment?.TaxableAmount ?? 0m;
                    dbContext.OrganizationLeaveEncashmentSnapshots.Add(leaveSnapshot);
                }

                foreach (var cashout in cashoutsByEmployee[emp.Id])
                {
                    cashout.PaySlip = slip;
                    cashout.State = StatutoryLeaveCashoutState.Attached;
                }
                foreach (var li in slip.LineItems)
                    li.OrganizationId = organizationId;
                newRun.PaySlips.Add(slip);
                dbContext.PayslipBranchAllocations.AddRange(
                    await payslipAllocationService.CalculateAsync(slip, emp, ct));
            }
            catch (Exception ex)
            {
                errors.Add($"Error generating payslip for Employee {emp.User.Email}: {ex.Message}");
            }
        }

        if (errors.Count != 0)
            throw new ApiException(400, $"Run failed with {errors.Count} errors. First error: {errors.First()}");

        if (newRun.PaySlips.Count == 0)
            throw new ApiException(400, "Calculation engine produced zero payslips.");

        // Aggregate run totals
        newRun.TotalEmployeesProcessed = newRun.PaySlips.Count;
        newRun.TotalGrossPay = newRun.PaySlips.Sum(p => p.GrossPay);
        newRun.TotalDeductions = newRun.PaySlips.Sum(p => p.TotalDeductions);
        newRun.TotalNetPay = newRun.PaySlips.Sum(p => p.NetPay);

        dbContext.PayrollRuns.Add(newRun);
        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        var response = Map.FromEntity(newRun);
        response.Currency = await dbContext.Branches.Where(b => b.Id == newRun.BranchId)
                                           .Select(b => b.Currency).FirstOrDefaultAsync(ct) ??
                            CurrencyCode.XXX;
        response.BranchName = await dbContext.Branches.Where(b => b.Id == newRun.BranchId)
                                             .Select(b => b.Name).SingleAsync(ct);

        await Send.CreatedAtAsync<GetPayrollRunEndpoint>(new { id = newRun.Id }, response, cancellation: ct);
    }

    private static int CalculateDeferredArrearsDays(Employee emp,
                                                    DateOnly payPeriodStart,
                                                    PaySchedule schedule)
    {
        if (schedule.MidMonthJoinBehavior != MidMonthJoinBehavior.DeferToNextCycle ||
            !schedule.DeferralCutoffDay.HasValue)
            return 0;

        var joined = emp.JoinedAt;
        var prevPeriodEnd = payPeriodStart.AddDays(-1);

        if (joined < payPeriodStart)
        {
            var cutoffMonth = prevPeriodEnd.Day >= schedule.DeferralCutoffDay.Value
                                  ? prevPeriodEnd.Month
                                  : prevPeriodEnd.AddMonths(-1).Month;

            var cutoffYear = prevPeriodEnd.Day >= schedule.DeferralCutoffDay.Value
                                 ? prevPeriodEnd.Year
                                 : prevPeriodEnd.AddMonths(-1).Year;

            var actualCutoffDay = Math.Min(
                schedule.DeferralCutoffDay.Value,
                DateTime.DaysInMonth(cutoffYear, cutoffMonth));
            var cutoffDate = new DateOnly(cutoffYear, cutoffMonth, actualCutoffDay);

            if (joined > cutoffDate && joined <= prevPeriodEnd)
                return prevPeriodEnd.DayNumber - joined.DayNumber + 1;
        }

        return 0;
    }
}

public sealed class CreatePayrollRunMapper : Mapper<CreatePayrollRunRequest, PayrollRunResponse, PayrollRun>
{
    public PayrollRun ToEntity(CreatePayrollRunRequest r, Guid organizationId)
        => new()
        {
            OrganizationId = organizationId,
            BranchId = r.BranchId,
            PayrollType = r.RunType,
            PayPeriodStart = r.PayPeriodStart,
            PayPeriodEnd = r.PayPeriodEnd,
            PayDate = r.PayDate,
            Status = PayrollRunStatus.Draft,
            PaySlips = []
        };

    public override PayrollRunResponse FromEntity(PayrollRun e)
        => new()
        {
            DeletedAt = e.DeletedAt,
            Id = e.Id,
            BranchId = e.BranchId,
            BranchName = string.Empty,
            PayPeriodStart = e.PayPeriodStart,
            PayPeriodEnd = e.PayPeriodEnd,
            Status = e.Status,
            TotalEmployeesProcessed = e.TotalEmployeesProcessed,
            TotalGrossPay = e.TotalGrossPay,
            TotalDeductions = e.TotalDeductions,
            TotalNetPay = e.TotalNetPay,
            CreatedAt = e.CreatedAt,
            PayScheduleId = e.PayScheduleId,
            ConcurrencyToken = e.xmin.ToString()
        };
}