using System.Net;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Seyal.Data;
using Seyal.Domain.Entities.Approvals;
using Seyal.Domain.Services.Approvals;
using Seyal.Features.LeaveManagement.Requests;
using Seyal.Infrastructure.Authentication;
using Seyal.Infrastructure.Storage;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.LeaveManagement.Requests;

public class GetRequestQueryTests(SeyalAppFixture app) : ApprovalTestBase(app)
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task GetRequest_LoadsCapabilitiesAndCompleteHistoryInTwoQueries(bool emptyCurrentRound)
    {
        var request = await SubmitAsync(ApprovalRequestType.Leave);
        (await DecideAsync(
             ApprovalRequestType.Leave,
             request.Id,
             await StepTokenAsync(ApprovalRequestType.Leave, request.Id, true),
             true))
            .StatusCode.ShouldBe(HttpStatusCode.OK);

        if (emptyCurrentRound)
        {
            await ExecuteDbContextAsync(async db =>
            {
                await using var transaction = await db.Database.BeginTransactionAsync();
                var leave = await db.LeaveRequests.SingleAsync(r => r.Id == request.Id);
                await new ApprovalExecutionEngine(db).MaterializeAsync(leave, default, approvalRequired: false);
                await db.SaveChangesAsync();
                await transaction.CommitAsync();
            });
        }
        await ExecuteDbContextAsync(async source =>
        {
            var capture = new SqlQueryCapture();
            var options = new DbContextOptionsBuilder<AppDbContext>(
                              (DbContextOptions<AppDbContext>)source.GetService<IDbContextOptions>())
                          .AddInterceptors(capture).Options;
            await using var db = new AppDbContext(options) { CurrentOrganizationId = DefaultOrganizationId };
            var actor = new Mock<ICurrentUserService> { CallBase = true };
            actor.SetupGet(u => u.EmployeeId).Returns(DefaultApproverId);
            actor.Setup(u => u.GetScope(It.IsAny<string>()))
                 .Returns(new UserPermissionScope(emptyCurrentRound, new HashSet<Guid>()));
            var endpoint = Factory.Create<GetRequestEndpoint>(
                context =>
                    context.AddTestServices(services =>
                    {
                        services.AddSingleton(db);
                        services.AddSingleton(actor.Object);
                    }),
                db,
                actor.Object,
                Mock.Of<IStorageService>());

            await endpoint.HandleAsync(new() { Id = request.Id }, default);

            capture.Queries.Count.ShouldBe(2);
            capture.Queries[0].ShouldContain("FROM \"LeaveRequests\"");
            capture.Queries[1].ShouldContain("FROM \"ApprovalRounds\"");
            capture.Queries[1].ShouldContain("RequestApprovalSteps");
            var response = endpoint.Response;
            response.Id.ShouldBe(request.Id);
            response.CapabilitiesLoaded.ShouldBeTrue();
            response.ApprovalSteps.Count.ShouldBe(2);
            response.ApprovalSteps.ShouldAllBe(s => s.ConcurrencyToken.Length > 0);
            response.ApprovalSteps.Single(s => s.DecisionActorEmployeeId == SecondApproverId)
                    .DecisionActorName.ShouldBe("Second Reviewer");
            response.ApprovalSteps.Single(s => s.ApproverEmployeeId == DefaultApproverId)
                    .DecisionActorName.ShouldBeNull();
            response.ApprovalRounds.ShouldAllBe(r => r.OverrideActorName == null);
            response.ApprovalRounds.Count.ShouldBe(emptyCurrentRound ? 2 : 1);

            if (emptyCurrentRound)
            {
                response.ApprovalRounds.Select(r => r.Number).ShouldBe([1, 2]);
                response.ApprovalSteps.ShouldAllBe(s => !s.IsCurrent && s.RoundNumber == 1);
                response.MyApprovalStepConcurrencyToken.ShouldBeNull();
            }
            else
            {
                response.CanApprove.ShouldBeTrue();
                response.MyApprovalStepConcurrencyToken.ShouldBe(
                    await StepTokenAsync(ApprovalRequestType.Leave, request.Id));
            }
        });
    }
}