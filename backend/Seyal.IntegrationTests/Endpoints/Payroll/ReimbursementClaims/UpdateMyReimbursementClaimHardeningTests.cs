using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Moq;
using Seyal.Data;
using Seyal.Domain.Common;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Domain.Services;
using Seyal.Features.Common.Services;
using Seyal.Features.Payroll.ReimbursementClaims;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Payroll.ReimbursementClaims;

public class UpdateMyReimbursementClaimHardeningTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Fact]
    public async Task FailedEditRestoresTheOriginalHoldAndReviewRound()
    {
        var first = await SubmitAsync(ApprovalRequestType.ReimbursementClaim);
        var (created, _) = await CreateIdempotentClient()
                               .POSTAsync<CreateMyReimbursementClaimEndpoint, CreateMyReimbursementClaimRequest,
                                   EmptyResponse>(
                                   new()
                                   {
                                       ReimbursementComponentId = ComponentId,
                                       ClaimDate = Today,
                                       ClaimedAmount = 900,
                                       Description = "Remaining capacity"
                                   });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var (edited, _) = await CreateIdempotentClient()
                              .PATCHAsync<UpdateMyReimbursementClaimEndpoint, UpdateMyReimbursementClaimRequest,
                                  EmptyResponse>(
                                  new()
                                  {
                                      Id = first.Id,
                                      IfMatch = $"\"{first.Token}\"",
                                      ReimbursementComponentId = ComponentId,
                                      ClaimDate = Today,
                                      ClaimedAmount = 200,
                                      Description = "Over capacity"
                                  });
        edited.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.ReimbursementBalances.AsNoTracking()
                     .SingleAsync()).PendingAmount.ShouldBe(1000);
            var claim = await db.ReimbursementClaims.AsNoTracking()
                                .SingleAsync(c => c.Id == first.Id);
            claim.ClaimedAmount.ShouldBe(100);
            claim.ReservedAmount.ShouldBe(100);
            (await db.ApprovalRounds.CountAsync(r => r.TargetRequestId == first.Id)).ShouldBe(1);
        });
    }

    [Fact]
    public async Task ComponentEditMovesTheHoldToTheNewBalance()
    {
        var request = await SubmitAsync(ApprovalRequestType.ReimbursementClaim);
        var componentId = await ExecuteDbContextAsync(async db =>
        {
            var component = new ReimbursementComponent
            {
                OrganizationId = DefaultOrganizationId,
                DisplayName = "Meals",
                Status = ComponentStatus.Active,
                MaxLimit = 500
            };
            db.ReimbursementComponents.Add(component);
            await db.SaveChangesAsync();

            return component.Id;
        });
        var (http, _) = await CreateIdempotentClient()
                            .PATCHAsync<UpdateMyReimbursementClaimEndpoint, UpdateMyReimbursementClaimRequest,
                                EmptyResponse>(
                                new()
                                {
                                    Id = request.Id,
                                    IfMatch = $"\"{request.Token}\"",
                                    ReimbursementComponentId = componentId,
                                    ClaimDate = Today,
                                    ClaimedAmount = 120,
                                    Description = "Corrected component"
                                });
        http.StatusCode.ShouldBe(HttpStatusCode.OK, await http.Content.ReadAsStringAsync());
        await ExecuteDbContextAsync(async db =>
        {
            var balances = await db.ReimbursementBalances.AsNoTracking()
                                   .ToDictionaryAsync(b => b.ReimbursementComponentId);
            balances[ComponentId].PendingAmount.ShouldBe(0);
            balances[componentId].PendingAmount.ShouldBe(120);
            var claim = await db.ReimbursementClaims.AsNoTracking()
                                .SingleAsync();
            claim.ReservationBalanceId.ShouldBe(balances[componentId].Id);
        });
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task FailedEdit_CannotBeFlushedByALaterScopedContextSave(bool changeComponent)
    {
        var request = await SubmitAsync(ApprovalRequestType.ReimbursementClaim);

        // Retain a real vote as well as the original hold when restarting review fails.
        var stepToken = await StepTokenAsync(ApprovalRequestType.ReimbursementClaim, request.Id);
        (await DecideAsync(ApprovalRequestType.ReimbursementClaim, request.Id, stepToken))
            .StatusCode.ShouldBe(HttpStatusCode.OK);
        var componentId = ComponentId;

        if (changeComponent)
        {
            componentId = await ExecuteDbContextAsync(async db =>
            {
                var component = new ReimbursementComponent
                {
                    OrganizationId = DefaultOrganizationId, DisplayName = "Replacement",
                    Status = ComponentStatus.Active,
                    MaxLimit = 50
                };
                db.ReimbursementComponents.Add(component);
                await db.SaveChangesAsync();

                return component.Id;
            });
        }

        await ExecuteDbContextAsync(async source =>
        {
            var actor = new Mock<ICurrentUserService> { CallBase = true };
            actor.SetupGet(u => u.OrganizationId).Returns(DefaultOrganizationId);
            actor.SetupGet(u => u.EmployeeId).Returns(DefaultEmployeeId);
            actor.SetupGet(u => u.UserId).Returns(DefaultUserId);
            actor.SetupGet(u => u.IsAuthenticated).Returns(true);
            actor.Setup(u => u.GetScope(It.IsAny<string>()))
                 .Returns(new UserPermissionScope(true, new HashSet<Guid>()));
            var clock = SeyalAppFixture.TimeProviderDictionary[TestExecutionId];
            await using var scoped = new AppDbContext(
                (DbContextOptions<AppDbContext>)source.GetService<IDbContextOptions>(),
                actor.Object,
                clock);
            var claim = await scoped.ReimbursementClaims.Include(c => c.ReservationBalance)
                                    .Include(c => c.ApprovalRounds).ThenInclude(r => r.Steps)
                                    .SingleAsync(c => c.Id == request.Id);
            var originalRound = claim.ApprovalRounds.Single(r => r.IsCurrent);
            var user = await scoped.Users.SingleAsync(u => u.Id == DefaultUserId);
            user.FirstName = "Saved after failed edit";

            // This direct handler invocation bypasses the endpoint preprocessor.
            var endpoint = Factory.Create<UpdateMyReimbursementClaimEndpoint>(
                scoped,
                actor.Object,
                Mock.Of<ITimezoneService>(),
                Mock.Of<ITimesheetEvaluationService>(),
                Mock.Of<IStorageService>());

            var error = await Should.ThrowAsync<ApiException>(() => endpoint.HandleAsync(
                            new()
                            {
                                Id = request.Id, IfMatch = $"\"{claim.xmin}\"", ReimbursementComponentId = componentId,
                                ClaimDate = Today, ClaimedAmount = changeComponent ? 100 : 1001,
                                Description = "Invalid replacement"
                            },
                            default));

            error.StatusCode.ShouldBe(409);
            claim.ClaimedAmount.ShouldBe(100);
            claim.ReservedAmount.ShouldBe(100);
            claim.ReservationBalance!.PendingAmount.ShouldBe(100);
            originalRound.IsCurrent.ShouldBeTrue();
            originalRound.Steps.Count(s => s.Status == ApprovalStepStatus.Approved).ShouldBe(1);
            scoped.ChangeTracker.Entries().Where(e => e.State != EntityState.Unchanged)
                  .Select(e => e.Entity).ShouldBe([user]);
            await scoped.SaveChangesAsync();
        });

        await ExecuteDbContextAsync(async db =>
        {
            var claim = await db.ReimbursementClaims.AsNoTracking().SingleAsync(c => c.Id == request.Id);
            claim.ClaimedAmount.ShouldBe(100);
            claim.ReservedAmount.ShouldBe(100);
            claim.ReimbursementComponentId.ShouldBe(ComponentId);
            (await db.ReimbursementBalances.AsNoTracking().SingleAsync()).PendingAmount.ShouldBe(100);
            (await db.ApprovalRounds.CountAsync(r => r.TargetRequestId == request.Id)).ShouldBe(1);
            (await db.RequestApprovalSteps.CountAsync(s => s.Round.TargetRequestId == request.Id &&
                                                           s.Status == ApprovalStepStatus.Approved)).ShouldBe(1);
            (await db.Users.AsNoTracking().SingleAsync(u => u.Id == DefaultUserId))
                .FirstName.ShouldBe("Saved after failed edit");
        });
    }
}