using System.Net;
using FastEndpoints;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Common;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.LeavePolicies;

public sealed class EarnedLeaveCoverageTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private static readonly DateOnly OrganizationStart = new(2090, 1, 1);

    [Fact]
    public async Task BenefitPreview_UsesTheProductionProrationRuleWithoutPosting()
    {
        var joined = OrganizationStart.AddDays(15);
        var (response, preview) = await CreateIdempotentClient()
                                      .POSTAsync<PreviewEarnedLeaveBenefitScheduleEndpoint,
                                          PreviewEarnedLeaveBenefitScheduleRequest,
                                          PreviewEarnedLeaveBenefitScheduleResponse>(
                                          new()
                                          {
                                              JoinedAt = joined, Through = OrganizationStart.AddMonths(1),
                                              Schedule = new()
                                              {
                                                  BranchId = DefaultBranchId, EffectiveFrom = OrganizationStart,
                                                  Terms = new()
                                                  {
                                                      JoiningGrantDays = 2m, CreditDays = 3.1m,
                                                      CreditFrequency = AccrualFrequency.Monthly,
                                                      FirstCredit = EarnedLeaveFirstCredit.ProratedFirstPeriod,
                                                      MaxBalanceDays = 30m
                                                  }
                                              }
                                          });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        preview!.ClosingOrganizationDays.ShouldBe(6.7m);
        preview.Movements[0].Date.ShouldBe(joined);
        preview.Movements[0].PeriodDays.ShouldBe(1.6m);
        await ExecuteDbContextAsync(db =>
        {
            db.EarnedLeaveBenefitSchedules.Any().ShouldBeFalse();
            db.LeaveTransactions.Any().ShouldBeFalse();

            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task BenefitSchedules_PublishCompleteTermsAndReadDatedOrganizationFallback()
    {
        var terms = new EarnedLeaveBenefitTerms
        {
            JoiningGrantDays = 2m, CreditDays = 1.25m, CreditFrequency = AccrualFrequency.Monthly,
            EligibilityAfterDays = 30, FirstCredit = EarnedLeaveFirstCredit.ProratedFirstPeriod,
            LeaveYearStartMonth = 4, MaxBalanceDays = 30m, CarryForwardDays = 15m,
            AllowOrganizationEncashment = true
        };
        var (posted, organization) = await CreateIdempotentClient()
                                         .POSTAsync<PublishEarnedLeaveBenefitScheduleEndpoint,
                                             PublishEarnedLeaveBenefitScheduleRequest,
                                             EarnedLeaveBenefitScheduleResponse>(
                                             new() { EffectiveFrom = OrganizationStart, Terms = terms });
        posted.StatusCode.ShouldBe(HttpStatusCode.Created);
        organization!.Terms.ShouldBe(terms);
        var detail = await CreateClient().GetAsync(posted.Headers.Location.ShouldNotBeNull());
        detail.StatusCode.ShouldBe(HttpStatusCode.OK);
        var (read, inherited) = await CreateClient()
                                    .GETAsync<GetEarnedLeaveBenefitScheduleEndpoint,
                                        GetEarnedLeaveBenefitScheduleRequest,
                                        EarnedLeaveBenefitScheduleResponse>(
                                        new() { BranchId = DefaultBranchId, AsOf = OrganizationStart });
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        inherited!.Id.ShouldBe(organization.Id);
        inherited.Terms.ShouldBe(terms);
    }

    [Fact]
    public async Task AsOfRead_EmployeeExceptionOverridesBranchWithoutChangingBranchDefault()
    {
        await PublishAsync(
            new()
            {
                BranchId = DefaultBranchId, EffectiveFrom = OrganizationStart,
                Regime = EarnedLeaveRegime.OrganizationOnly
            });
        await PublishAsync(
            new()
            {
                BranchId = DefaultBranchId, EmployeeId = DefaultEmployeeId, EffectiveFrom = OrganizationStart,
                Regime = EarnedLeaveRegime.OshCode, AppropriateGovernment = OshAppropriateGovernment.State,
                OshWorkerCategory = OshWorkerCategory.Adolescent,
                ApprovedOshRounding = StatutoryEarnedLeaveRounding.KeepFractionToTwoDecimals,
                ApprovalReference = "Reviewed employee exception"
            });
        var (response, selected) = await CreateClient()
                                       .GETAsync<GetEarnedLeaveCoverageEndpoint, GetEarnedLeaveCoverageRequest,
                                           EarnedLeaveCoverageResponse>(
                                           new() { EmployeeId = DefaultEmployeeId, AsOf = OrganizationStart });
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        selected!.EmployeeId.ShouldBe(DefaultEmployeeId);
        selected.Regime.ShouldBe(EarnedLeaveRegime.OshCode);
        selected.OshWorkerCategory.ShouldBe(OshWorkerCategory.Adolescent);
        (await ReadAsync(OrganizationStart)).Regime.ShouldBe(EarnedLeaveRegime.OrganizationOnly);
    }

    [Fact]
    public async Task AsOfRead_UsesDatedBranchOverrideAndResumesOrganizationInheritance()
    {
        await PublishAsync(
            new()
            {
                EffectiveFrom = OrganizationStart, Regime = EarnedLeaveRegime.OshCode,
                AppropriateGovernment = OshAppropriateGovernment.Central,
                ApprovalReference = "Organization coverage review"
            });
        var overrideStart = OrganizationStart.AddMonths(1);
        await PublishAsync(
            new()
            {
                BranchId = DefaultBranchId, EffectiveFrom = overrideStart, Regime = EarnedLeaveRegime.TamilNaduShops,
                ApprovalReference = "Branch coverage review"
            });
        var inheritanceStart = overrideStart.AddMonths(1);
        await PublishAsync(
            new()
            {
                BranchId = DefaultBranchId, EffectiveFrom = inheritanceStart,
                Regime = EarnedLeaveRegime.InheritOrganization
            });

        var inherited = await ReadAsync(overrideStart.AddDays(-1));
        inherited.BranchId.ShouldBeNull();
        inherited.Regime.ShouldBe(EarnedLeaveRegime.OshCode);
        inherited.AppropriateGovernment.ShouldBe(OshAppropriateGovernment.Central);
        var overridden = await ReadAsync(overrideStart);
        overridden.BranchId.ShouldBe(DefaultBranchId);
        overridden.Regime.ShouldBe(EarnedLeaveRegime.TamilNaduShops);
        var restored = await ReadAsync(inheritanceStart);
        restored.Id.ShouldBe(inherited.Id);
    }

    [Fact]
    public async Task Publish_RejectsDuplicateOrganizationDate()
    {
        var request = new PublishEarnedLeaveCoverageRequest
        {
            EffectiveFrom = OrganizationStart, Regime = EarnedLeaveRegime.OrganizationOnly
        };

        await PublishAsync(request);
        var (duplicate, _) = await CreateIdempotentClient()
                                 .POSTAsync<PublishEarnedLeaveCoverageEndpoint, PublishEarnedLeaveCoverageRequest,
                                     ProblemDetails>(request);

        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task AsOfRead_MissingCoverage_ReturnsNotFound()
    {
        var (response, _) = await CreateClient()
                                .GETAsync<GetEarnedLeaveCoverageEndpoint, GetEarnedLeaveCoverageRequest, EmptyResponse>(
                                    new() { BranchId = DefaultBranchId, AsOf = OrganizationStart });

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Theory, InlineData(179, 0, false), InlineData(179, 1, true)]
    public async Task Preview_OshSeparatesEligibilityDaysFromDaysThatEarnLeave(int workedDays,
                                                                               int eligibilityOnlyDays,
                                                                               bool eligible)
    {
        await PublishAsync(
            new()
            {
                EffectiveFrom = OrganizationStart, Regime = EarnedLeaveRegime.OshCode,
                AppropriateGovernment = OshAppropriateGovernment.Central, ApprovalReference = "Reviewed OSH coverage"
            });

        var (response, result) = await CreateIdempotentClient()
                                     .POSTAsync<PreviewStatutoryEarnedLeaveEndpoint, PreviewStatutoryEarnedLeaveRequest,
                                         PreviewStatutoryEarnedLeaveResponse>(
                                         new()
                                         {
                                             BranchId = DefaultBranchId, Through = OrganizationStart.AddMonths(8),
                                             Osh = new()
                                             {
                                                 JoinedAt = OrganizationStart, WorkedDays = workedDays,
                                                 EligibilityOnlyDays = eligibilityOnlyDays,
                                                 QualifyingSeparation = true
                                             }
                                         });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var osh = result!.Osh.ShouldNotBeNull();
        osh.ThresholdDays.ShouldBe(180);
        osh.Eligible.ShouldBe(eligible);
        osh.UnroundedEarnedDays.ShouldBe(8.95m);
        osh.UnroundedUsableDays.ShouldBe(eligible ? 8.95m : 0m);
        osh.UnroundedSeparationDays.ShouldBe(8.95m);
        await ExecuteDbContextAsync(db =>
        {
            db.LeaveTransactions.Any().ShouldBeFalse();

            return Task.CompletedTask;
        });
    }

    [Theory, InlineData(15, false), InlineData(16, true)]
    public async Task Preview_CombinedReportsBothRegimesAndUsesWorkedDaysForOshMidyearThreshold(int worked,
        bool eligible)
    {
        await PublishAsync(
            new()
            {
                EffectiveFrom = OrganizationStart, Regime = EarnedLeaveRegime.Combined,
                AppropriateGovernment = OshAppropriateGovernment.State, ApprovalReference = "Reviewed overlap"
            });
        var yearEnd = new DateOnly(2090, 12, 31);
        var (response, result) = await CreateIdempotentClient()
                                     .POSTAsync<PreviewStatutoryEarnedLeaveEndpoint, PreviewStatutoryEarnedLeaveRequest,
                                         PreviewStatutoryEarnedLeaveResponse>(
                                         new()
                                         {
                                             Through = yearEnd,
                                             Osh = new()
                                             {
                                                 JoinedAt = yearEnd.AddDays(-60), WorkedDays = worked,
                                                 EligibilityOnlyDays = 1,
                                                 WorkerCategory = OshWorkerCategory.Adolescent
                                             },
                                             TamilNaduContinuousServiceStart = yearEnd.AddYears(-1)
                                         });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var osh = result!.Osh.ShouldNotBeNull();
        osh.ThresholdDays.ShouldBe(16);
        osh.RateDivisor.ShouldBe(15);
        osh.EligibilityDays.ShouldBe(worked + 1);
        osh.DaysCountedTowardThreshold.ShouldBe(worked);
        osh.Eligible.ShouldBe(eligible);
        var tamilNadu = result.TamilNadu.ShouldNotBeNull();
        tamilNadu.CurrentServicePeriodStart.ShouldBe(yearEnd);
        tamilNadu.PeriodGrantDays.ShouldBe(12m);
        tamilNadu.AccumulationLimitDays.ShouldBe(45m);
    }

    [Fact]
    public async Task Preview_TamilNaduFlagsAnInterruptionAboveTheContinuousServiceLimit()
    {
        await PublishAsync(
            new()
            {
                EffectiveFrom = OrganizationStart, Regime = EarnedLeaveRegime.TamilNaduShops,
                ApprovalReference = "Reviewed Tamil Nadu coverage"
            });
        var request = new PreviewStatutoryEarnedLeaveRequest
        {
            Through = OrganizationStart.AddYears(1),
            TamilNaduContinuousServiceStart = OrganizationStart,
            TamilNaduInterruptions = Enumerable.Range(0, 91)
                                               .Select(i => new TamilNaduServiceInterruption(
                                                   OrganizationStart.AddDays(i),
                                                   TamilNaduServiceInterruptionKind.SicknessAccidentOrAuthorisedLeave))
                                               .ToArray()
        };
        var aboveLimit = (await PreviewAsync(request)).TamilNadu.ShouldNotBeNull();
        aboveLimit.PeriodGrantDays.ShouldBe(0m);
        aboveLimit.PeriodsRequiringReview.Single().AuthorisedAbsenceDays.ShouldBe(91);

        var atLimit = (await PreviewAsync(
                           request with
                           {
                               TamilNaduInterruptions = request.TamilNaduInterruptions.Take(90).ToArray()
                           })).TamilNadu.ShouldNotBeNull();
        atLimit.PeriodGrantDays.ShouldBe(12m);
        atLimit.PeriodsRequiringReview.ShouldBeEmpty();
    }

    [Fact]
    public async Task ReviewedDayPreview_ReportsMissingDatesAndUsesLatestAuthorizedRevision()
    {
        var first = new DateOnly(2025, 1, 1);
        var second = first.AddDays(1);
        await ExecuteDbContextAsync(async db =>
        {
            db.EarnedLeaveCoverages.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = first, Regime = EarnedLeaveRegime.OshCode,
                    AppropriateGovernment = OshAppropriateGovernment.Central, ApprovalReference = "Reviewed coverage"
                });
            db.TimeSheets.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Date = first,
                    Status = AttendanceStatus.Present, HoursWorked = 7.5m
                });
            await db.SaveChangesAsync();
        });
        var preview = new PreviewStatutoryEarnedLeaveRequest
        {
            BranchId = DefaultBranchId, Through = second, Osh = new() { EmployeeId = DefaultEmployeeId }
        };
        var initial = await PreviewAsync(preview);
        initial.Osh.ShouldBeNull();
        initial.MissingOshFactDates.ShouldBe(new[] { first, second });
        initial.OshReviewEvidence.Single(e => e.Date == first).HoursWorked.ShouldBe(7.5m);
        initial.OshReviewEvidence.Single(e => e.Date == second).TimesheetId.ShouldBeNull();

        var request = new ReviewEarnedLeaveDayRequest
        {
            EmployeeId = DefaultEmployeeId, Date = first, Kind = OshEarnedLeaveDayKind.Neither,
            Evidence = "Original attendance review"
        };
        var (posted, revision) = await CreateIdempotentClient()
                                     .POSTAsync<ReviewEarnedLeaveDayEndpoint, ReviewEarnedLeaveDayRequest,
                                         EarnedLeaveDayResponse>(request);
        posted.StatusCode.ShouldBe(HttpStatusCode.Created);
        revision!.Revision.ShouldBe(1);

        var correction = request with
        {
            Kind = OshEarnedLeaveDayKind.Worked, Evidence = "Approved attendance correction",
            IfMatch = ConcurrencyTokenHelper.ToHeader(revision.ConcurrencyToken)
        };
        var (corrected, latest) = await CreateIdempotentClient()
                                      .POSTAsync<ReviewEarnedLeaveDayEndpoint, ReviewEarnedLeaveDayRequest,
                                          EarnedLeaveDayResponse>(correction);
        corrected.StatusCode.ShouldBe(HttpStatusCode.Created);
        latest!.Revision.ShouldBe(2);
        var (read, current) = await CreateClient()
                                  .GETAsync<GetEarnedLeaveDayEndpoint, GetEarnedLeaveDayRequest,
                                      EarnedLeaveDayResponse>(new() { EmployeeId = DefaultEmployeeId, Date = first });
        read.StatusCode.ShouldBe(HttpStatusCode.OK);
        current!.ConcurrencyToken.ShouldBe(latest.ConcurrencyToken);
        var (stale, _) = await CreateIdempotentClient()
                             .POSTAsync<ReviewEarnedLeaveDayEndpoint, ReviewEarnedLeaveDayRequest, ProblemDetails>(
                                 correction);
        stale.StatusCode.ShouldBe(HttpStatusCode.PreconditionFailed);

        var (secondPosted, _) = await CreateIdempotentClient()
                                    .POSTAsync<ReviewEarnedLeaveDayEndpoint, ReviewEarnedLeaveDayRequest,
                                        EarnedLeaveDayResponse>(
                                        request with
                                        {
                                            Date = second, Kind = OshEarnedLeaveDayKind.AnnualLeave,
                                            Evidence = "Approved annual leave"
                                        });
        secondPosted.StatusCode.ShouldBe(HttpStatusCode.Created);
        var complete = await PreviewAsync(preview);
        complete.MissingOshFactDates.ShouldBeEmpty();
        var osh = complete.Osh.ShouldNotBeNull();
        osh.WorkedDays.ShouldBe(1);
        osh.EligibilityDays.ShouldBe(2);
    }

    private async Task<PreviewStatutoryEarnedLeaveResponse> PreviewAsync(PreviewStatutoryEarnedLeaveRequest request)
    {
        var (response, preview) = await CreateIdempotentClient()
                                      .POSTAsync<PreviewStatutoryEarnedLeaveEndpoint, PreviewStatutoryEarnedLeaveRequest
                                          ,
                                          PreviewStatutoryEarnedLeaveResponse>(request);
        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return preview.ShouldNotBeNull();
    }

    private async Task PublishAsync(PublishEarnedLeaveCoverageRequest request)
    {
        var (response, _) = await CreateIdempotentClient()
                                .POSTAsync<PublishEarnedLeaveCoverageEndpoint, PublishEarnedLeaveCoverageRequest,
                                    EarnedLeaveCoverageResponse>(request);

        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        var detail = await CreateClient().GetAsync(response.Headers.Location.ShouldNotBeNull());
        detail.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private async Task<EarnedLeaveCoverageResponse> ReadAsync(DateOnly date)
    {
        var (response, coverage) = await CreateClient()
                                       .GETAsync<GetEarnedLeaveCoverageEndpoint, GetEarnedLeaveCoverageRequest,
                                           EarnedLeaveCoverageResponse>(
                                           new() { BranchId = DefaultBranchId, AsOf = date });

        response.StatusCode.ShouldBe(HttpStatusCode.OK);

        return coverage.ShouldNotBeNull();
    }
}