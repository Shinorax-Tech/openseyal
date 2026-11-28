using FastEndpoints;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Seyal.Data;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Resignations;
using Seyal.Features.Notifications.Events;
using Seyal.Features.Notifications.Handlers;
using Seyal.Features.Notifications.Handlers.Resignations;
using Seyal.Features.Notifications.Models;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.Notifications.Handlers.Resignations;

public class ResignationSubmittedHandlerTests(SeyalAppFixture app) : SeyalTestBase(app)
{
    [Fact]
    public async Task GetTargetsAsync_UsesMaterializedApproversWithoutAddingAdministrativeReaders()
    {
        var client = await CreateApproverClientAsync();
        var supervisor = Guid.Parse(client.DefaultRequestHeaders.GetValues("X-Test-EmployeeId").Single());
        var today = DateOnly.FromDateTime(App.Services.GetRequiredService<TimeProvider>().GetUtcNow().UtcDateTime);
        var (http, request) = await CreateIdempotentClient()
                                  .POSTAsync<CreateMyResignationEndpoint, CreateMyResignationRequest,
                                      ResignationResponse>(
                                      new() { RequestedLastWorkingDay = today.AddDays(30), Reason = "Leaving" });
        http.IsSuccessStatusCode.ShouldBeTrue(await http.Content.ReadAsStringAsync());
        await ExecuteDbContextAsync(async db =>
        {
            var handler = new RecipientProbe(App.Services.GetRequiredService<IServiceScopeFactory>());
            var targets = await handler.TargetsAsync(
                              db,
                              new()
                              {
                                  OrganizationId = DefaultOrganizationId, BranchId = DefaultBranchId,
                                  EmployeeId = DefaultEmployeeId, ResignationId = request.Id
                              });
            targets.Select(t => t.EmployeeId).Order().ShouldBe(new[] { supervisor }.Order());
        });
    }

    private sealed class RecipientProbe(IServiceScopeFactory factory)
        : ResignationNotificationHandler<ResignationSubmittedEvent>(
            factory,
            NullLogger<BaseNotificationHandler<ResignationSubmittedEvent>>.Instance)
    {
        protected override NotificationEventType EventType => NotificationEventType.ResignationSubmitted;
        protected override bool NotifyReviewers => true;
        protected override bool NotifyEmployee => false;

        public Task<List<TargetUser>> TargetsAsync(AppDbContext db,
                                                   ResignationSubmittedEvent ev)
            => GetTargetsAsync(db, ev, default);
    }
}