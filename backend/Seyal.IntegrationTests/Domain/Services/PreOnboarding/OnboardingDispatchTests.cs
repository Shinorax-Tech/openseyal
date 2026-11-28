using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.IntegrationTests.Endpoints.CoreHR.PreOnboarding;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services.PreOnboarding;

public class OnboardingDispatchTests(SeyalAppFixture app) : PreOnboardingTestBase(app)
{
    [Fact]
    public async Task QueueFailure_RetainsProtectedPayload_AndRetryUsesSnapshotWithRefreshedLink()
    {
        var (c, token) = await OpenAsync();
        var record = await ExecuteDbContextAsync(db
                         => db.OnboardingDispatches.SingleAsync(x
                             => x.CandidateOnboardingId == c.Id && x.Kind == OnboardingDispatchKind.Offer));
        record.ProtectedPayload.ShouldNotContain(token);
        record.ProtectedPayload.ShouldNotContain(c.Email);
        var queue = new Mock<IOnboardingEmailQueue>();
        queue.Setup(x => x.EnqueueAsync(It.IsAny<OnboardingMail>(), It.IsAny<CancellationToken>()))
             .ThrowsAsync(new InvalidOperationException("private failure"));
        SeyalAppFixture.OnboardingEmailQueues[TestExecutionId] = queue.Object;
        var job = new OnboardingDispatchJob(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            App.Services.GetRequiredService<TimeProvider>(),
            NullLogger<OnboardingDispatchJob>.Instance);
        await job.ProcessAsync(record.Id, DefaultOrganizationId, default);
        record = await ExecuteDbContextAsync(db => db.OnboardingDispatches.SingleAsync(x => x.Id == record.Id));
        record.CompletedAt.ShouldBeNull();
        record.LastError.ShouldBe(nameof(InvalidOperationException));
        record.ProtectedPayload.ShouldNotBeEmpty();
        await ExecuteDbContextAsync(async db =>
        {
            var template = await db.OnboardingTemplates.SingleAsync(x => x.Type == OnboardingTemplateType.OfferLetter);
            template.BodyTemplate = "changed after offer";
            var row = await db.OnboardingDispatches.SingleAsync(x => x.Id == record.Id);
            row.NextAttemptAt = DateTime.UtcNow.AddDays(-1);
            await db.SaveChangesAsync();
        });
        OnboardingMail? received = null;
        queue.Setup(x => x.EnqueueAsync(It.IsAny<OnboardingMail>(), It.IsAny<CancellationToken>()))
             .Callback<OnboardingMail, CancellationToken>((mail, _) => received = mail).Returns(Task.CompletedTask);
        await job.ProcessAsync(record.Id, DefaultOrganizationId, default);
        received.ShouldNotBeNull();
        received.Body.ShouldContain(token);
        received.Body.ShouldContain("<table");
        received.Body.ShouldNotContain("changed after offer");
        record = await ExecuteDbContextAsync(db => db.OnboardingDispatches.SingleAsync(x => x.Id == record.Id));
        record.CompletedAt.ShouldNotBeNull();
        record.ProtectedPayload.ShouldBeEmpty();
        await job.ProcessAsync(record.Id, DefaultOrganizationId, default);
        queue.Verify(x => x.EnqueueAsync(It.IsAny<OnboardingMail>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task JoiningEmail_IsNotQueuedAfterNewMandatoryRequirement()
    {
        var (c, token) = await OpenAsync();
        c = await DetailsAsync(c, token);
        c = await PostAsync<CandidateDetailResponse>("portal/submit", new { }, c.ConcurrencyToken, token);
        c = await ActionAsync(c, "send-joining-letter");
        await RequirementAsync();
        var record = await ExecuteDbContextAsync(db
                         => db.OnboardingDispatches.SingleAsync(x
                             => x.CandidateOnboardingId == c.Id && x.Kind == OnboardingDispatchKind.Joining));
        var queue = new Mock<IOnboardingEmailQueue>();
        SeyalAppFixture.OnboardingEmailQueues[TestExecutionId] = queue.Object;
        var job = new OnboardingDispatchJob(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            App.Services.GetRequiredService<TimeProvider>(),
            NullLogger<OnboardingDispatchJob>.Instance);
        await job.ProcessAsync(record.Id, DefaultOrganizationId, default);
        queue.Verify(x => x.EnqueueAsync(It.IsAny<OnboardingMail>(), It.IsAny<CancellationToken>()), Times.Never);
        record = await ExecuteDbContextAsync(db => db.OnboardingDispatches.SingleAsync(x => x.Id == record.Id));
        record.LastError.ShouldBe("VerificationRequired");
        record.CompletedAt.ShouldNotBeNull();
    }
}