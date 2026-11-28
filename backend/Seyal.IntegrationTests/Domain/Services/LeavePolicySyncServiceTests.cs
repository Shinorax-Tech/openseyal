using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Seyal.Data;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Leave;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.LeaveManagement.LeavePolicies;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services;

public class LeavePolicySyncServiceTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    private LeavePolicySyncService Sync(AppDbContext db)
    {
        var clock = App.Services.GetRequiredService<TimeProvider>();

        return new(db, new EmployeeAssignmentService(db, clock), clock);
    }

    [Fact]
    public async Task VersionedBenefit_ReplaysChronologicallyWithoutDuplicateCredits()
    {
        var first = new DateOnly(2026, 1, 1);
        await ExecuteDbContextAsync(async db =>
        {
            db.EarnedLeaveBenefitSchedules.AddRange(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = first,
                    CreditFrequency = AccrualFrequency.Monthly, CreditDays = 1m, LeaveYearStartMonth = 1,
                    MaxBalanceDays = 30m, CarryForwardDays = 30m
                },
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                    EffectiveFrom = first.AddMonths(1),
                    CreditFrequency = AccrualFrequency.Monthly, CreditDays = 2m, LeaveYearStartMonth = 1,
                    MaxBalanceDays = 30m, CarryForwardDays = 30m
                });
            await db.SaveChangesAsync();

            var clock = App.Services.GetRequiredService<TimeProvider>();
            var benefits = new EarnedLeaveBenefitReconciler(db, new EmployeeAssignmentService(db, clock));
            await benefits.ReconcileBranchAsync(DefaultBranchId, first.AddMonths(2));
            await benefits.ReconcileBranchAsync(DefaultBranchId, first.AddMonths(2));

            await using var tx = await db.Database.BeginTransactionAsync();
            await Sync(db).AccrueAsync(DefaultBranchId, first.AddMonths(2));
            await db.SaveChangesAsync();
            await tx.CommitAsync();

            (await db.LeaveBalances.SingleAsync()).Balance.ShouldBe(5m);
            (await db.EarnedLeaveBenefitCheckpoints.SingleAsync()).ProcessedThrough.ShouldBe(first.AddMonths(2));
            var ledger = await db.LeaveTransactions.OrderBy(t => t.AttributionDate).ToListAsync();
            ledger.Select(t => t.Change).ShouldBe(new[] { 1m, 2m, 2m });
            ledger.Select(t => t.AttributionDate).ShouldBe(
                new DateOnly?[] { first, first.AddMonths(1), first.AddMonths(2) });
        });
    }

    [Fact]
    public async Task VersionedBenefit_CatchUpUsesDueDateBalanceBeforeALaterDebit()
    {
        var due = new DateOnly(2026, 3, 1);
        await ExecuteDbContextAsync(async db =>
        {
            db.EarnedLeaveBenefitSchedules.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = due,
                    CreditFrequency = AccrualFrequency.Monthly,
                    CreditDays = 3m, MaxBalanceDays = 5m, CarryForwardDays = 5m, LeaveYearStartMonth = 1
                });
            db.LeaveBalances.Add(
                new() { OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Balance = 1m });
            db.LeaveTransactions.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    LeaveType = LeaveType.Earned,
                    Type = LeaveTransactionType.Debit, Change = -4m, OrganizationEarnedChange = -4m,
                    AttributionDate = due.AddDays(1)
                });
            await db.SaveChangesAsync();

            var benefits = new EarnedLeaveBenefitReconciler(db, new EmployeeAssignmentService(db, db.Clock));
            await benefits.ReconcileBranchAsync(DefaultBranchId, due.AddDays(2));

            (await db.LeaveBalances.SingleAsync()).Balance.ShouldBe(1m);
            (await db.LeaveTransactions.CountAsync()).ShouldBe(1);
            (await db.EarnedLeaveBenefitCheckpoints.SingleAsync()).ProcessedThrough.ShouldBe(due.AddDays(2));
        });
    }

    [Fact]
    public async Task VersionedBenefit_GrantsJoiningAndProratedDaysAndCatchesUpOnlyThroughExit()
    {
        var joined = new DateOnly(2026, 1, 16);
        var exit = new DateOnly(2026, 2, 10);
        await ExecuteDbContextAsync(async db =>
        {
            var employee = new Employee
            {
                OrganizationId = DefaultOrganizationId,
                User = new()
                {
                    OrganizationId = DefaultOrganizationId, ClerkId = Guid.NewGuid().ToString(),
                    Email = $"{Guid.NewGuid()}@test.com"
                },
                JoinedAt = joined, ExitDate = exit, Status = EmployeeStatus.Separated,
                Assignments =
                [
                    new() { OrganizationId = DefaultOrganizationId, EffectiveFrom = joined, BranchId = DefaultBranchId }
                ]
            };
            db.Employees.Add(employee);
            db.EarnedLeaveBenefitSchedules.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EffectiveFrom = joined.AddDays(-1),
                    CreditFrequency = AccrualFrequency.Monthly, CreditDays = 3.1m,
                    JoiningGrantDays = 2m, FirstCredit = EarnedLeaveFirstCredit.ProratedFirstPeriod,
                    LeaveYearStartMonth = 1, MaxBalanceDays = 30m, CarryForwardDays = 30m
                });
            await db.SaveChangesAsync();

            var clock = App.Services.GetRequiredService<TimeProvider>();
            var benefits = new EarnedLeaveBenefitReconciler(db, new EmployeeAssignmentService(db, clock));
            await benefits.ReconcileBranchAsync(DefaultBranchId, new(2026, 3, 1));

            (await db.LeaveBalances.SingleAsync(b => b.EmployeeId == employee.Id)).Balance.ShouldBe(6.7m);
            (await db.EarnedLeaveBenefitCheckpoints.SingleAsync(c => c.EmployeeId == employee.Id))
                .ProcessedThrough.ShouldBe(exit);
            var ledger = await db.LeaveTransactions.Where(t => t.EmployeeId == employee.Id)
                                 .OrderBy(t => t.AttributionDate).ThenByDescending(t => t.Change).ToListAsync();
            ledger.Select(t => t.Change).ShouldBe(new[] { 2m, 1.6m, 3.1m });
            ledger.Select(t => t.AttributionDate).ShouldBe(new DateOnly?[] { joined, joined, new(2026, 2, 1) });
        });
    }

    [Fact]
    public async Task AnnualReset_LapsesAndCreditsOnlyOnConfiguredMonth_AndRetryDoesNotCreditAgain()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.LeavePolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, Type = LeavePolicyType.Casual,
                    Frequency = AccrualFrequency.Yearly,
                    ResetMonth = 4, AccrualRate = 12, MaxCarryForward = 3, MaxBalance = 20
                });
            db.LeaveBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    LeaveType = LeaveType.Casual,
                    Balance = 8
                });
            await db.SaveChangesAsync();
            await using var tx = await db.Database.BeginTransactionAsync();
            await Sync(db).AccrueAsync(DefaultBranchId, new(2026, 1, 1));
            await db.SaveChangesAsync();
            (await db.LeaveBalances.SingleAsync()).Balance.ShouldBe(8);
            (await db.LeaveTransactions.CountAsync()).ShouldBe(0);
            await Sync(db).AccrueAsync(DefaultBranchId, new(2026, 4, 1));
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        });
        await ExecuteDbContextAsync(async db =>
        {
            await using var tx = await db.Database.BeginTransactionAsync();
            await Sync(db).AccrueAsync(DefaultBranchId, new(2026, 4, 1));
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            (await db.LeaveBalances.SingleAsync()).Balance.ShouldBe(15);
            var ledger = await db.LeaveTransactions.OrderBy(t => t.Change).ToListAsync();
            ledger.Count.ShouldBe(2);
            ledger[0].Change.ShouldBe(-5);
            ledger[0].Type.ShouldBe(LeaveTransactionType.Debit);
            ledger[1].Change.ShouldBe(12);
            ledger[1].Note.ShouldBe("Annual leave allocation");
            ledger.Sum(t => t.Change).ShouldBe(7);
        });
    }

    [Fact]
    public async Task Accrual_ResolvesOverridesAndDefaultsPerType_AndHonorsQuarterlyBoundaries()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.LeavePolicies.AddRange(
                new LeavePolicy
                {
                    OrganizationId = DefaultOrganizationId, Type = LeavePolicyType.Casual, AccrualRate = 10,
                    MaxBalance = 20
                },
                new LeavePolicy
                {
                    OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId, Type = LeavePolicyType.Casual,
                    AccrualRate = 3,
                    MaxBalance = 20, MaxCarryForward = 20
                },
                new LeavePolicy
                {
                    OrganizationId = DefaultOrganizationId, Type = LeavePolicyType.Sick, AccrualRate = 4,
                    MaxBalance = 20,
                    Frequency = AccrualFrequency.Quarterly
                });
            await db.SaveChangesAsync();
            await using var tx = await db.Database.BeginTransactionAsync();
            await Sync(db).AccrueAsync(DefaultBranchId, new(2026, 2, 1));
            await db.SaveChangesAsync();
            (await db.LeaveBalances.SingleAsync()).Balance.ShouldBe(3);
            await Sync(db).AccrueAsync(DefaultBranchId, new(2026, 4, 1));
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            (await db.LeaveBalances.SingleAsync(b => b.LeaveType == LeaveType.Sick)).Balance.ShouldBe(4);
            (await db.LeaveBalances.SingleAsync(b => b.LeaveType == LeaveType.Casual)).Balance.ShouldBe(6);
        });
    }

    [Fact]
    public async Task FutureHire_OnboardingCapsSickAllocation()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.LeavePolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, Type = LeavePolicyType.Sick, AccrualRate = 10,
                    MaxBalance = 4
                });
            await db.SaveChangesAsync();
            var today = await new EmployeeAssignmentService(db, App.Services.GetRequiredService<TimeProvider>())
                            .TodayAsync(DefaultOrganizationId);
            var user = new User
            {
                ClerkId = Guid.NewGuid().ToString(), Email = $"{Guid.NewGuid()}@test.com",
                OrganizationId = DefaultOrganizationId
            };
            var employee = new Employee
            {
                User = user,
                UserId = user.Id,
                OrganizationId = DefaultOrganizationId,
                JoinedAt = today.AddDays(10),
                Status = EmployeeStatus.Active,
                Assignments =
                [
                    new()
                    {
                        OrganizationId = DefaultOrganizationId, EffectiveFrom = today.AddDays(10),
                        BranchId = DefaultBranchId
                    }
                ]
            };
            db.Employees.Add(employee);
            await Sync(db).AllocateOnboardingLeavesAsync(employee);
            await db.SaveChangesAsync();
            await Sync(db).AllocateOnboardingLeavesAsync(employee);
            await db.SaveChangesAsync();
            var balance = await db.LeaveBalances.SingleAsync(b => b.EmployeeId == employee.Id);
            balance.LeaveType.ShouldBe(LeaveType.Sick);
            balance.Balance.ShouldBe(4);
            var ledger = await db.LeaveTransactions.SingleAsync(t => t.EmployeeId == employee.Id);
            ledger.Change.ShouldBe(4);
            ledger.AttributionDate.ShouldBe(employee.JoinedAt);
            ledger.BranchId.ShouldBe(DefaultBranchId);
        });
    }

    [Fact]
    public async Task ScheduledTransfer_PreservesEarnedBalanceAndLaterCredits()
    {
        var targetBranch = Guid.Empty;
        await ExecuteDbContextAsync(async db =>
        {
            var today = await new EmployeeAssignmentService(db, App.Services.GetRequiredService<TimeProvider>())
                            .TodayAsync(DefaultOrganizationId);
            var employee = await db.Employees.Include(e => e.Assignments).SingleAsync(e => e.Id == DefaultEmployeeId);
            employee.EmployeeCode = "HQ-001";
            employee.Assignments.Single().EffectiveTo = today;
            var branch = new Branch { OrganizationId = DefaultOrganizationId, Name = "Transferred", Code = "TR" };
            db.Branches.Add(branch);
            targetBranch = branch.Id;
            db.EmployeeAssignments.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, BranchId = branch.Id,
                    EffectiveFrom = today
                });
            db.LeavePolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, BranchId = branch.Id, Type = LeavePolicyType.Sick,
                    AccrualRate = 3,
                    MaxBalance = 20
                });
            db.LeaveBalances.Add(
                new() { OrganizationId = DefaultOrganizationId, EmployeeId = employee.Id, Balance = 8 });
            await db.SaveChangesAsync();
            await using var tx = await db.Database.BeginTransactionAsync();
            await Sync(db).ApplyScheduledTransfersAsync(branch.Id);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            (await db.LeaveBalances.SingleAsync()).Balance.ShouldBe(8);
            (await db.LeaveTransactions.CountAsync()).ShouldBe(0);
        });

        // A later manual credit should survive repeated daily processing.
        await ExecuteDbContextAsync(async db =>
        {
            var balance = await db.LeaveBalances.SingleAsync();
            balance.Balance += 2;
            db.LeaveTransactions.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    LeaveType = LeaveType.Earned, Type = LeaveTransactionType.Credit, Change = 2
                });
            await db.SaveChangesAsync();
            await using var tx = await db.Database.BeginTransactionAsync();
            await Sync(db).ApplyScheduledTransfersAsync(targetBranch);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            balance.Balance.ShouldBe(10);
            (await db.LeaveTransactions.CountAsync()).ShouldBe(1);
        });
    }

    [Theory, InlineData(8, 0, 20, 12, 12, -8, 12), InlineData(8, 3, 20, 12, 15, -5, 12),
     InlineData(8, 6, 5, 12, 5, -3, 0)]
    public async Task CarryForward_ReconcilesLedger_WhenDisabledOrLimitedByMaximumBalance(int opening,
        int maxCarry,
        int maxBalance,
        int allowance,
        int closing,
        int lapse,
        int credit)
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.LeavePolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, Type = LeavePolicyType.Casual,
                    Frequency = AccrualFrequency.Monthly,
                    ResetMonth = 4, AccrualRate = allowance, MaxCarryForward = maxCarry, MaxBalance = maxBalance
                });
            db.LeaveBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    LeaveType = LeaveType.Casual,
                    Balance = opening
                });
            await db.SaveChangesAsync();
            await using var tx = await db.Database.BeginTransactionAsync();
            await Sync(db).AccrueAsync(DefaultBranchId, new(2026, 4, 1));
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            (await db.LeaveBalances.SingleAsync()).Balance.ShouldBe(closing);
            var ledger = await db.LeaveTransactions.ToListAsync();
            ledger.Count.ShouldBe(2);
            ledger.Single(t => t.Type == LeaveTransactionType.Debit).Change.ShouldBe(lapse);
            ledger.Single(t => t.Type == LeaveTransactionType.Credit).Change.ShouldBe(credit);
            ledger.Sum(t => t.Change).ShouldBe(closing - opening);
        });
    }

    [Fact]
    public async Task FixedPolicyAccrual_PreservesExistingEarnedBalanceAndReservations()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.LeaveBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId, Balance = 8, PendingDays = 5
                });
            await db.SaveChangesAsync();

            await using var tx = await db.Database.BeginTransactionAsync();
            await Sync(db).AccrueAsync(DefaultBranchId, new(2026, 2, 1));
            await db.SaveChangesAsync();
            await Sync(db).AccrueAsync(DefaultBranchId, new(2026, 2, 1));
            await db.SaveChangesAsync();
            await tx.CommitAsync();

            var balance = await db.LeaveBalances.SingleAsync();
            balance.Balance.ShouldBe(8);
            balance.PendingDays.ShouldBe(5);
            (await db.LeaveTransactions.CountAsync()).ShouldBe(0);
        });
    }

    [Fact]
    public async Task CreatingBranchOverride_DoesNotAddAllowanceToExistingDefaultBalance()
    {
        await ExecuteDbContextAsync(async db =>
        {
            db.LeavePolicies.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, Type = LeavePolicyType.Casual, AccrualRate = 10,
                    MaxBalance = 20
                });
            db.LeaveBalances.Add(
                new()
                {
                    OrganizationId = DefaultOrganizationId, EmployeeId = DefaultEmployeeId,
                    LeaveType = LeaveType.Casual,
                    Balance = 8
                });
            await db.SaveChangesAsync();
        });
        var (http, _) = await CreateIdempotentClient()
                            .POSTAsync<CreateLeavePolicyEndpoint, CreateLeavePolicyRequest, LeavePolicyResponse>(
                                new()
                                {
                                    BranchId = DefaultBranchId, Type = LeavePolicyType.Casual, AccrualRate = 5,
                                    MaxBalance = 20
                                });
        http.StatusCode.ShouldBe(HttpStatusCode.Created);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.LeaveBalances.SingleAsync()).Balance.ShouldBe(8);
            (await db.LeaveTransactions.CountAsync()).ShouldBe(0);
        });
    }
}

public class LeavePolicySyncLocalDateTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    protected override bool SeedDefaultBranchAndEmployee => false;

    [Theory, InlineData("Asia/Kolkata", "2030-01-09T20:00:00Z", 10, 7),
     InlineData("America/Los_Angeles", "2030-01-10T02:00:00Z", 9, 3)]
    public async Task Onboarding_UsesOrganizationLocalDateForPolicyAndLedger_WhenOrganizationIsUnloaded(string timezone,
        string instant,
        int localDay,
        int allowance)
    {
        var clock = new Mock<TimeProvider>();
        clock.Setup(c => c.GetUtcNow()).Returns(DateTimeOffset.Parse(instant));
        SeyalAppFixture.TimeProviderDictionary[TestExecutionId] = clock.Object;
        var organizationId = DefaultOrganizationId;
        var firstBranch = new Branch { OrganizationId = organizationId, Name = "Initial", Code = "INI", IsHq = true };
        var nextBranch = new Branch { OrganizationId = organizationId, Name = "Transfer", Code = "TR" };
        await ExecuteDbContextAsync(
            async db =>
            {
                var organization = await db.Organizations.SingleAsync(o => o.Id == organizationId);
                organization.Timezone = timezone;
                db.Branches.AddRange(firstBranch, nextBranch);
                db.LeavePolicies.AddRange(
                    new LeavePolicy
                    {
                        OrganizationId = organizationId, BranchId = firstBranch.Id, Type = LeavePolicyType.Sick,
                        AccrualRate = 3, MaxBalance = 20
                    },
                    new LeavePolicy
                    {
                        OrganizationId = organizationId, BranchId = nextBranch.Id, Type = LeavePolicyType.Sick,
                        AccrualRate = 7, MaxBalance = 20
                    });
                await db.SaveChangesAsync();
            },
            organizationId);

        var employeeId = Guid.NewGuid();
        await ExecuteDbContextAsync(
            async db =>
            {
                var employee = new Employee
                {
                    Id = employeeId, OrganizationId = organizationId, JoinedAt = new(2030, 1, 8),
                    User = new()
                    {
                        OrganizationId = organizationId, ClerkId = Guid.NewGuid().ToString(),
                        Email = $"{Guid.NewGuid()}@test.com"
                    },

                    // Onboarding must resolve its own date, independently of entity display/work-date state.
                    AssignmentInstant = new(2040, 1, 1, 0, 0, 0, TimeSpan.Zero),
                    AssignmentDateOverride = new(2030, 1, 8),
                    Assignments =
                    [
                        new()
                        {
                            OrganizationId = organizationId, BranchId = firstBranch.Id,
                            EffectiveFrom = new(2030, 1, 8), EffectiveTo = new(2030, 1, 10)
                        },
                        new()
                        {
                            OrganizationId = organizationId, BranchId = nextBranch.Id, EffectiveFrom = new(2030, 1, 10)
                        }
                    ]
                };
                db.Employees.Add(employee);
                employee.Organization.ShouldBeNull();
                var sync =
                    new LeavePolicySyncService(db, new EmployeeAssignmentService(db, clock.Object), clock.Object);
                await sync.AllocateOnboardingLeavesAsync(employee);
                employee.AssignmentDateOverride.ShouldBe(new DateOnly(2030, 1, 8));
                await db.SaveChangesAsync();
                await sync.AllocateOnboardingLeavesAsync(employee);
                await db.SaveChangesAsync();
            },
            organizationId);

        await ExecuteDbContextAsync(
            async db =>
            {
                var balance = await db.LeaveBalances.AsNoTracking().SingleAsync(b => b.EmployeeId == employeeId);
                balance.Balance.ShouldBe(allowance);
                var ledger = await db.LeaveTransactions.AsNoTracking().SingleAsync(t => t.EmployeeId == employeeId);
                ledger.Change.ShouldBe(allowance);
                ledger.AttributionDate.ShouldBe(new DateOnly(2030, 1, localDay));
                ledger.BranchId.ShouldBe(localDay == 10 ? nextBranch.Id : firstBranch.Id);
            },
            organizationId);
    }
}