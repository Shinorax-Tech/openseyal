using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Domain.Services.Payroll;
using Seyal.Features.Approvals;
using Seyal.Features.Common;
using Seyal.Features.LeaveManagement;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.Features.LeaveManagement.Requests;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.LeavePolicies;

public sealed class StatutoryEarnedLeaveLedgerTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task ReviewedSharedCoverage_MatchesOldAndNewDaysWithoutDuplicatingBalance()
    {
        var first = new DateOnly(2026, 1, 1);
        var through = first.AddDays(179);
        var oldLotId = await ExecuteDbContextAsync(async db =>
        {
            var oldCoverage = new EarnedLeaveCoverage
            {
                OrganizationId = DefaultOrganizationId, EffectiveFrom = first, Regime = EarnedLeaveRegime.OshCode,
                AppropriateGovernment = OshAppropriateGovernment.Central, ApprovalReference = "Earlier approved rights"
            };
            db.EarnedLeaveCoverages.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = first.AddMonths(1),
                    Regime = EarnedLeaveRegime.Combined,
                    AppropriateGovernment = OshAppropriateGovernment.Central,
                    ApprovalReference = "Reviewed shared rights",
                    CombinedTreatment = CombinedEarnedLeaveTreatment.ReviewedSharedCredits
                });
            var oldLot = new StatutoryLeaveLot
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Coverage = oldCoverage,
                SourceRegime = EarnedLeaveRegime.OshCode, PeriodStart = first,
                AssessmentThrough = first.AddDays(30), AvailableFrom = first.AddDays(30),
                GrantedDays = 5m, RemainingDays = 5m
            };
            db.StatutoryLeaveLots.Add(oldLot);
            db.LeaveBalances.Add(
                new() { OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Balance = 5m });
            db.LeaveTransactions.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    LeaveType = LeaveType.Earned,
                    Type = LeaveTransactionType.Credit, Change = 5m, AttributionDate = oldLot.AvailableFrom
                });
            db.EarnedLeaveDayFacts.AddRange(
                Enumerable.Range(0, 180).Select(i => new EarnedLeaveDayFact
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, BranchId = DefaultBranchId,
                    Date = first.AddDays(i), Revision = 1, Kind = OshEarnedLeaveDayKind.Worked,
                    Evidence = "Reviewed time evidence", ReviewedByUserId = DefaultUserId
                }));
            await db.SaveChangesAsync();

            return oldLot.Id;
        });
        var grant = new GrantStatutoryEarnedLeaveRequest
        {
            EmployeeId = DefaultEmployeeId, Through = through, ReviewReference = "Approved matching of common days",
            OshWorkerCategory = OshWorkerCategory.Standard,
            ApprovedOshRounding = StatutoryEarnedLeaveRounding.KeepFractionToTwoDecimals,
            ReviewedTamilNaduServiceStart = first.AddYears(-1), ReviewedNewSharedDays = 4m,
            ReviewedExistingShares = [new(oldLotId, 5m)]
        };
        var (created, result) = await CreateIdempotentClient()
                                    .POSTAsync<GrantStatutoryEarnedLeaveEndpoint, GrantStatutoryEarnedLeaveRequest,
                                        GrantStatutoryEarnedLeaveResponse>(grant);
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        result!.GrantedDays.ShouldBe(7m);
        result.AssessedDays.ShouldBe(12m);
        result.Sources!.Single(s => s.Regime == EarnedLeaveRegime.OshCode).AssessedDays.ShouldBe(9m);
        result.Sources!.Single(s => s.Regime == EarnedLeaveRegime.TamilNaduShops).AssessedDays.ShouldBe(12m);
        var (repeat, unchanged) = await CreateIdempotentClient()
                                      .POSTAsync<GrantStatutoryEarnedLeaveEndpoint, GrantStatutoryEarnedLeaveRequest,
                                          GrantStatutoryEarnedLeaveResponse>(grant);
        repeat.StatusCode.ShouldBe(HttpStatusCode.OK, await repeat.Content.ReadAsStringAsync());
        unchanged!.GrantedDays.ShouldBe(0m);
        unchanged.PreviouslyGrantedDays.ShouldBe(12m);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.LeaveBalances.SingleAsync()).Balance.ShouldBe(12m);
            (await db.LeaveTransactions.SumAsync(t => t.Change)).ShouldBe(12m);
            (await db.StatutoryLeaveLots.Where(l => l.SharedTamilNaduPeriodStart == first)
                     .SumAsync(l => l.RemainingDays)).ShouldBe(9m);
            (await db.StatutoryLeaveLots.SingleAsync(l => l.SharedFromLotId == oldLotId))
                .SharedTransferredDays.ShouldBe(5m);
            (await db.StatutoryLeaveLots.SingleAsync(l => l.SourceRegime == EarnedLeaveRegime.TamilNaduShops))
                .RemainingDays.ShouldBe(3m);
        });
    }

    [Fact]
    public async Task ApprovedIndependentCoverage_TracksEachSourceAndPostsEachCreditOnce()
    {
        var first = new DateOnly(2026, 1, 1);
        var through = first.AddDays(179);
        await ExecuteDbContextAsync(async db =>
        {
            db.EarnedLeaveCoverages.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = first, Regime = EarnedLeaveRegime.Combined,
                    AppropriateGovernment = OshAppropriateGovernment.Central,
                    ApprovalReference = "Approved separate benefits",
                    CombinedTreatment = CombinedEarnedLeaveTreatment.IndependentGrants
                });
            db.EarnedLeaveDayFacts.AddRange(
                Enumerable.Range(0, 180).Select(i => new EarnedLeaveDayFact
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, BranchId = DefaultBranchId,
                    Date = first.AddDays(i), Revision = 1, Kind = OshEarnedLeaveDayKind.Worked,
                    Evidence = "Reviewed day register", ReviewedByUserId = DefaultUserId
                }));
            await db.SaveChangesAsync();
        });
        var grant = new GrantStatutoryEarnedLeaveRequest
        {
            EmployeeId = DefaultEmployeeId, Through = through, ReviewReference = "Approved separate credits",
            OshWorkerCategory = OshWorkerCategory.Standard,
            ApprovedOshRounding = StatutoryEarnedLeaveRounding.KeepFractionToTwoDecimals,
            ReviewedTamilNaduServiceStart = first.AddYears(-1)
        };
        var (created, result) = await CreateIdempotentClient()
                                    .POSTAsync<GrantStatutoryEarnedLeaveEndpoint, GrantStatutoryEarnedLeaveRequest,
                                        GrantStatutoryEarnedLeaveResponse>(grant);
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        result!.GrantedDays.ShouldBe(21m);

        var (retried, second) = await CreateIdempotentClient()
                                    .POSTAsync<GrantStatutoryEarnedLeaveEndpoint, GrantStatutoryEarnedLeaveRequest,
                                        GrantStatutoryEarnedLeaveResponse>(grant);
        retried.StatusCode.ShouldBe(HttpStatusCode.OK);
        second!.GrantedDays.ShouldBe(0m);
        await ExecuteDbContextAsync(async db =>
        {
            var lots = await db.StatutoryLeaveLots.ToListAsync();
            lots.Single(l => l.SourceRegime == EarnedLeaveRegime.OshCode).GrantedDays.ShouldBe(9m);
            lots.Single(l => l.SourceRegime == EarnedLeaveRegime.TamilNaduShops).GrantedDays.ShouldBe(12m);
            (await db.LeaveBalances.SingleAsync()).Balance.ShouldBe(21m);
        });
    }

    [Fact]
    public async Task ScheduledAssessment_QueuesMissingDaysAndPostsOnceAfterReview()
    {
        var first = new DateOnly(2026, 1, 1);
        var through = first.AddDays(179);
        await ExecuteDbContextAsync(async db =>
        {
            db.EarnedLeaveCoverages.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = first, Regime = EarnedLeaveRegime.OshCode,
                    AppropriateGovernment = OshAppropriateGovernment.Central, ApprovalReference = "Reviewed profile",
                    AutoPost = true, OshWorkerCategory = OshWorkerCategory.Standard,
                    ApprovedOshRounding = StatutoryEarnedLeaveRounding.KeepFractionToTwoDecimals
                });
            db.EarnedLeaveDayFacts.AddRange(
                Enumerable.Range(0, 179).Select(i => new EarnedLeaveDayFact
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, BranchId = DefaultBranchId,
                    Date = first.AddDays(i), Revision = 1, Kind = OshEarnedLeaveDayKind.Worked,
                    Evidence = "Reviewed attendance register", ReviewedByUserId = DefaultUserId
                }));
            await db.SaveChangesAsync();

            var assignments = new EmployeeAssignmentService(db, db.Clock);
            var service = new StatutoryEarnedLeaveReconciler(db, assignments, new(db), new(db), db.Clock);
            await service.ReconcileBranchAsync(DefaultBranchId, through);
            (await db.StatutoryLeaveReviewIssues.SingleAsync(i => i.EmployeeId == DefaultEmployeeId))
                .ResolvedAt.ShouldBeNull();
            (await db.StatutoryLeaveLots.AnyAsync()).ShouldBeFalse();

            db.EarnedLeaveCoverages.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = through.AddDays(1),
                    Regime = EarnedLeaveRegime.OrganizationOnly
                });
            await db.SaveChangesAsync();
            await service.ReconcileBranchAsync(DefaultBranchId, through.AddDays(1));
            var openIssue = await db.StatutoryLeaveReviewIssues.SingleAsync(i => i.EmployeeId == DefaultEmployeeId);
            openIssue.ResolvedAt.ShouldBeNull();
            openIssue.Regime.ShouldBe(EarnedLeaveRegime.OshCode);

            db.EarnedLeaveDayFacts.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, BranchId = DefaultBranchId,
                    Date = through, Revision = 1, Kind = OshEarnedLeaveDayKind.AnnualLeave,
                    Evidence = "Approved leave record", ReviewedByUserId = DefaultUserId
                });
            await db.SaveChangesAsync();
            await service.ReconcileBranchAsync(DefaultBranchId, through);
            await service.ReconcileBranchAsync(DefaultBranchId, through);

            (await db.StatutoryLeaveReviewIssues.SingleAsync(i => i.EmployeeId == DefaultEmployeeId))
                .ResolvedAt.ShouldNotBeNull();
            (await db.StatutoryLeaveLots.SingleAsync()).RemainingDays.ShouldBe(8.95m);
            (await db.LeaveTransactions.SingleAsync()).Change.ShouldBe(8.95m);
        });
    }

    [Fact]
    public async Task OshYearEnd_SupplementalQuoteCanConsumeTheRemainderAndRejectsFractionsBelowStoragePrecision()
    {
        var asOf = new DateOnly(2025, 12, 31);
        await ExecuteDbContextAsync(async db =>
        {
            var coverage = new EarnedLeaveCoverage
            {
                OrganizationId = DefaultOrganizationId, EffectiveFrom = new(asOf.Year, 1, 1),
                Regime = EarnedLeaveRegime.OshCode, AppropriateGovernment = OshAppropriateGovernment.Central,
                ApprovalReference = "Reviewed year-end entitlement"
            };
            db.StatutoryLeaveLots.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Coverage = coverage,
                    PeriodStart = coverage.EffectiveFrom, AvailableFrom = asOf, AssessmentThrough = asOf,
                    GrantedDays = 3m, PayableDays = 3m
                });
            await db.SaveChangesAsync();
        });
        var request = new ApproveStatutoryLeaveCashoutRequest
        {
            EmployeeId = DefaultEmployeeId, Kind = StatutoryLeaveCashoutKind.YearEndExcess, AsOf = asOf,
            DailyWage = 1000m, WageEvidence = "Verified wages", ReviewReference = "Reviewed annual cashout"
        };
        var (subCent, _) = await CreateIdempotentClient()
                               .POSTAsync<ApproveStatutoryLeaveCashoutEndpoint, ApproveStatutoryLeaveCashoutRequest,
                                   EmptyResponse>(request with { Days = 0.004m });
        subCent.StatusCode.ShouldBe(HttpStatusCode.BadRequest);

        foreach (var days in new[] { 1m, 2m })
        {
            var (approved, quote) = await CreateIdempotentClient()
                                        .POSTAsync<ApproveStatutoryLeaveCashoutEndpoint,
                                            ApproveStatutoryLeaveCashoutRequest,
                                            StatutoryLeaveCashoutResponse>(request with { Days = days });
            approved.StatusCode.ShouldBe(HttpStatusCode.Created, await approved.Content.ReadAsStringAsync());
            quote!.PayoutAmount.ShouldBe(days * 1000m);
            await ExecuteDbContextAsync(async db =>
            {
                var payable = await db.StatutoryLeaveCashouts.Include(c => c.Allocations).ThenInclude(a => a.Lot)
                                      .SingleAsync(c => c.Id == quote.Id);
                await StatutoryLeaveCashoutAccounting.ApplyAsync(db, payable, true, CancellationToken.None);
                await db.SaveChangesAsync();
            });
        }

        await ExecuteDbContextAsync(async db =>
        {
            (await db.StatutoryLeaveCashouts.CountAsync()).ShouldBe(2);
            var lot = await db.StatutoryLeaveLots.SingleAsync();
            lot.PayableDays.ShouldBe(0m);
            lot.PayableReservedDays.ShouldBe(0m);
        });
    }

    [Fact]
    public async Task FormXX_ExportsTheReviewedWorkerPageAndEscapesSpreadsheetFormulas()
    {
        const int year = 2026;
        await ExecuteDbContextAsync(async db =>
        {
            db.EarnedLeaveCoverages.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = new(year, 1, 1),
                    Regime = EarnedLeaveRegime.OshCode,
                    AppropriateGovernment = OshAppropriateGovernment.Central, ApprovalReference = "Reviewed profile"
                });
            await db.SaveChangesAsync();
        });
        var (created, page) = await CreateIdempotentClient()
                                  .POSTAsync<PublishOshLeaveRegisterEndpoint, PublishOshLeaveRegisterRequest,
                                      OshLeaveRegisterResponse>(
                                      new()
                                      {
                                          EmployeeId = DefaultEmployeeId, Year = year, WorkerRegisterNumber = "W-32",
                                          FatherName = "Parent",
                                          ReviewReference = "Reviewed by the register keeper",
                                          Rows = [new() { AccumulatedCarryForwardDays = 4m, Remarks = "=SUM(1,1)" }]
                                      });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        page!.Revision.ShouldBe(1);
        var downloaded = await CreateClient()
                             .GetAsync($"/api/v1/leaves/policies/earned-coverage/form-xx/{DefaultEmployeeId}/{year}");
        downloaded.StatusCode.ShouldBe(HttpStatusCode.OK);
        downloaded.Content.Headers.ContentType!.MediaType.ShouldBe("text/csv");
        var csv = await downloaded.Content.ReadAsStringAsync();
        csv.ShouldContain("\"FORM XX\"");
        csv.ShouldContain("\"W-32\"");
        csv.ShouldContain("\"'=SUM(1,1)\"");
    }

    [Fact]
    public async Task OshYearEnd_KeepsProtectedGrantAndDefersExcessPendingUntilRefusal()
    {
        var through = new DateOnly(2026, 1, 1);
        var leave = new LeaveRequest
        {
            OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Type = LeaveType.Earned,
            TotalDays = 31m, Reason = "Pending annual leave",
            StartDate = through.AddDays(10), EndDate = through.AddDays(50)
        };
        await ExecuteDbContextAsync(async db =>
        {
            var coverage = new EarnedLeaveCoverage
            {
                OrganizationId = DefaultOrganizationId, EffectiveFrom = through.AddYears(-1),
                Regime = EarnedLeaveRegime.OshCode,
                AppropriateGovernment = OshAppropriateGovernment.Central, ApprovalReference = "Reviewed"
            };
            var lot = new StatutoryLeaveLot
            {
                OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Coverage = coverage,
                PeriodStart = through.AddYears(-1), AvailableFrom = through.AddDays(-15),
                AssessmentThrough = through.AddDays(-15), GrantedDays = 37m, RemainingDays = 37m, ReservedDays = 31m
            };
            db.StatutoryLeaveLots.AddRange(
                lot,
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Coverage = coverage,
                    PeriodStart = lot.PeriodStart, AvailableFrom = lot.AvailableFrom,
                    AssessmentThrough = lot.AssessmentThrough, ProtectedRefusal = true, RemainingDays = 1m
                });
            db.StatutoryLeaveAllocations.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, Lot = lot, Request = leave, Date = leave.StartDate,
                    Days = 31m
                });
            db.LeaveBalances.Add(
                new() { OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Balance = 38m });
            await db.SaveChangesAsync();
        });

        await ExecuteDbContextAsync(async db =>
        {
            var service = new OshLeaveRolloverService(db, new EmployeeAssignmentService(db, db.Clock));
            await service.ReconcileBranchAsync(DefaultBranchId, through);
            await service.ReconcileBranchAsync(DefaultBranchId, through.AddDays(1));
            var ordinary = await db.StatutoryLeaveLots.SingleAsync(l => !l.ProtectedRefusal);
            ordinary.PayableDays.ShouldBe(6m);
            ordinary.RemainingDays.ShouldBe(31m);
            (await db.StatutoryLeaveAllocations.SingleAsync()).PayableOnReleaseDays.ShouldBe(1m);
        });
        await CheckAsync(32m, 31m, 31m);

        await DecideAsync(leave.Id, ApprovalDecision.Reject);
        await CheckAsync(31m, 0m, 0m);
        var rejected = (await FindEntityAsync<LeaveRequest>(leave.Id))!;
        var (response, _) = await CreateIdempotentClient()
                                .POSTAsync<ProtectRefusedEarnedLeaveEndpoint, ProtectRefusedEarnedLeaveRequest,
                                    ProtectRefusedEarnedLeaveResponse>(
                                    new()
                                    {
                                        RequestId = leave.Id, Days = 1m, ReviewReference = "Refusal reviewed",
                                        IfMatch = ConcurrencyTokenHelper.ToHeader(rejected.xmin)
                                    });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());
        await CheckAsync(32m, 0m, 0m);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.StatutoryLeaveLots.SumAsync(l => l.PayableDays)).ShouldBe(6m);
            (await db.StatutoryLeaveLots.Where(l => l.ProtectedRefusal).SumAsync(l => l.RemainingDays))
                .ShouldBe(2m);
        });
    }

    [Fact]
    public async Task OshAssessment_GrantReservationRefusalAndReversalPreserveExactDays()
    {
        var first = new DateOnly(2025, 1, 1);
        var through = first.AddDays(179);
        await ExecuteDbContextAsync(async db =>
        {
            db.EarnedLeaveCoverages.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = first, Regime = EarnedLeaveRegime.OshCode,
                    AppropriateGovernment = OshAppropriateGovernment.Central,
                    ApprovalReference = "Reviewed historic coverage"
                });
            db.EarnedLeaveDayFacts.AddRange(
                Enumerable.Range(0, 180).Select(i => new EarnedLeaveDayFact
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, BranchId = DefaultBranchId,
                    Date = first.AddDays(i), Revision = 1,
                    Kind = i == 179 ? OshEarnedLeaveDayKind.AnnualLeave : OshEarnedLeaveDayKind.Worked,
                    Evidence = "Reviewed statutory register", ReviewedByUserId = DefaultUserId
                }));
            await db.SaveChangesAsync();
        });

        var grant = new GrantStatutoryEarnedLeaveRequest
        {
            EmployeeId = DefaultEmployeeId, Through = through, ReviewReference = "Approved entitlement assessment",
            OshWorkerCategory = OshWorkerCategory.Standard,
            ApprovedOshRounding = StatutoryEarnedLeaveRounding.KeepFractionToTwoDecimals
        };
        var (granted, result) = await CreateIdempotentClient()
                                    .POSTAsync<GrantStatutoryEarnedLeaveEndpoint, GrantStatutoryEarnedLeaveRequest,
                                        GrantStatutoryEarnedLeaveResponse>(grant);
        granted.StatusCode.ShouldBe(HttpStatusCode.Created, await granted.Content.ReadAsStringAsync());
        result!.GrantedDays.ShouldBe(8.95m);
        var (duplicateGrant, unchanged) = await CreateIdempotentClient()
                                              .POSTAsync<GrantStatutoryEarnedLeaveEndpoint,
                                                  GrantStatutoryEarnedLeaveRequest,
                                                  GrantStatutoryEarnedLeaveResponse>(grant);
        duplicateGrant.StatusCode.ShouldBe(HttpStatusCode.OK);
        unchanged!.GrantedDays.ShouldBe(0m);

        var monday = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(7));
        monday = monday.AddDays((7 + (int)DayOfWeek.Monday - (int)monday.DayOfWeek) % 7);
        var rejected = await SubmitAsync(monday);
        await CheckAsync(8.95m, 1m, 1m);
        await DecideAsync(rejected.Id, ApprovalDecision.Reject);
        await CheckAsync(8.95m, 0m, 0m);

        var rejectedRequest = (await FindEntityAsync<LeaveRequest>(rejected.Id))!;
        var protect = new ProtectRefusedEarnedLeaveRequest
        {
            RequestId = rejected.Id, Days = 1m, ReviewReference = "Qualifying refusal confirmed",
            IfMatch = ConcurrencyTokenHelper.ToHeader(rejectedRequest.xmin)
        };
        var (protectedResponse, _) = await CreateIdempotentClient()
                                         .POSTAsync<ProtectRefusedEarnedLeaveEndpoint, ProtectRefusedEarnedLeaveRequest,
                                             ProtectRefusedEarnedLeaveResponse>(protect);
        protectedResponse.StatusCode.ShouldBe(
            HttpStatusCode.Created,
            await protectedResponse.Content.ReadAsStringAsync());
        var (duplicateRefusal, _) = await CreateIdempotentClient()
                                        .POSTAsync<ProtectRefusedEarnedLeaveEndpoint, ProtectRefusedEarnedLeaveRequest,
                                            ProblemDetails>(protect);
        duplicateRefusal.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var secondRefused = await SubmitAsync(monday);
        await DecideAsync(secondRefused.Id, ApprovalDecision.Reject);
        var secondRequest = (await FindEntityAsync<LeaveRequest>(secondRefused.Id))!;
        var (duplicateDate, _) = await CreateIdempotentClient()
                                     .POSTAsync<ProtectRefusedEarnedLeaveEndpoint, ProtectRefusedEarnedLeaveRequest,
                                         ProblemDetails>(
                                         protect with
                                         {
                                             RequestId = secondRefused.Id,
                                             IfMatch = ConcurrencyTokenHelper.ToHeader(secondRequest.xmin)
                                         });
        duplicateDate.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        var next = await SubmitAsync(monday.AddDays(7));
        await DecideAsync(next.Id, ApprovalDecision.Approve);
        await CheckAsync(7.95m, 0m, 0m);
        var approved = (await FindEntityAsync<LeaveRequest>(next.Id))!;
        var (cancelled, _) = await CreateIdempotentClient(approved.xmin.ToString())
                                 .POSTAsync<CancelMyRequestEndpoint, CancelMyRequest, MyLeaveRequestResponse>(
                                     new() { Id = next.Id });
        cancelled.StatusCode.ShouldBe(HttpStatusCode.OK, await cancelled.Content.ReadAsStringAsync());
        await CheckAsync(8.95m, 0m, 0m);

        await ExecuteDbContextAsync(async db =>
        {
            var lots = await db.StatutoryLeaveLots.ToListAsync();
            lots.Single(l => l.ProtectedRefusal).RemainingDays.ShouldBe(1m);
            lots.Single(l => !l.ProtectedRefusal).RemainingDays.ShouldBe(7.95m);
            (await db.LeaveTransactions.SumAsync(t => t.Change)).ShouldBe(8.95m);
            (await db.StatutoryLeaveAllocations.SingleAsync(a => a.RequestId == next.Id)).State
                .ShouldBe(StatutoryLeaveAllocationState.Reversed);
        });
    }

    private async Task<MyLeaveRequestResponse> SubmitAsync(DateOnly date)
    {
        var (response, result) = await CreateIdempotentClient()
                                     .POSTAsync<CreateMyRequestEndpoint, CreateMyRequest, MyLeaveRequestResponse>(
                                         new()
                                         {
                                             Type = LeaveType.Earned, StartDate = date, EndDate = date,
                                             Reason = "Earned leave"
                                         });
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync());

        return result.ShouldNotBeNull();
    }

    private async Task DecideAsync(Guid requestId, ApprovalDecision decision)
    {
        var reviewer = await CreateApproverClientAsync();
        var (response, _) = await reviewer.ReviewAsync<EmptyResponse>(
                                this,
                                ApprovalRequestType.Leave,
                                decision,
                                false,
                                new()
                                {
                                    Id = requestId, Reason = "Reviewed",
                                    IfMatch = ConcurrencyTokenHelper.ToHeader(
                                        await GetApprovalStepTokenAsync(requestId))
                                });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private Task CheckAsync(decimal posted, decimal pending, decimal lotReserved)
        => ExecuteDbContextAsync(async db =>
        {
            var balance = await db.LeaveBalances.SingleAsync();
            balance.Balance.ShouldBe(posted);
            balance.PendingDays.ShouldBe(pending);
            (await db.StatutoryLeaveLots.SumAsync(l => l.ReservedDays)).ShouldBe(lotReserved);
        });
}