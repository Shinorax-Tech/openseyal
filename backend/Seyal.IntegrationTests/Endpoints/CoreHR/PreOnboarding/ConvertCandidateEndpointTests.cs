using System.Net;
using System.Text.Json;
using Clerk.BackendAPI.Models.Operations;
using Clerk.BackendAPI.Utils.Retries;
using FastEndpoints;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Seyal.Domain.Entities;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.Invitations;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;
using RevokeInvitationRequest = Seyal.Features.CoreHR.Invitations.RevokeInvitationRequest;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.PreOnboarding;

public class ConvertCandidateEndpointTests(SeyalAppFixture app) : PreOnboardingTestBase(app)
{
    private OnboardingDispatchJob Worker()
        => new(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            App.Services.GetRequiredService<TimeProvider>(),
            NullLogger<OnboardingDispatchJob>.Instance);

    private async Task<(CandidateDetailResponse Candidate, ConversionResponse Conversion)> ConvertAsync(
        bool withDocument = false)
    {
        var requirement = withDocument ? await RequirementAsync() : Guid.Empty;
        var (c, token) = await OpenAsync();
        c = await DetailsAsync(c, token);
        if (withDocument)
            c = await UploadAsync(c, token, requirement);
        c = await PostAsync<CandidateDetailResponse>("portal/submit", new { }, c.ConcurrencyToken, token);
        if (withDocument)
            c = await ActionAsync(c, $"documents/{c.Documents.Single().Id}/review", new { Status = "Verified" });
        var conversion = await PostAsync<ConversionResponse>(
                             $"candidates/{c.Id}/convert",
                             new { },
                             c.ConcurrencyToken,
                             status: HttpStatusCode.Accepted);

        return (await GetAsync(c.Id), conversion);
    }

    private void ProviderReady()
    {
        ClerkMock.Setup(c => c.Invitations.ListAsync(It.IsAny<ListInvitationsRequest>(), It.IsAny<RetryConfig>()))
                 .ReturnsAsync(new ListInvitationsResponse { InvitationList = [] });
        MockInvitation();
    }

    private async Task<Guid> DispatchId(Guid candidate)
        => await ExecuteDbContextAsync(db
               => db.OnboardingDispatches
                    .Where(x => x.CandidateOnboardingId == candidate &&
                                x.Kind == OnboardingDispatchKind.ClerkInvitation).Select(x => x.Id).SingleAsync());

    [Fact]
    public async Task DeleteInvitation_ProviderFailure_PreservesCandidateHandoffAndInvitation()
    {
        var (candidate, conversion) = await ConvertAsync(true);
        ProviderReady();
        await Worker().ProcessAsync(await DispatchId(candidate.Id), DefaultOrganizationId, default);
        candidate = await GetAsync(candidate.Id);
        ClerkMock.Setup(c => c.Invitations.RevokeAsync(It.IsAny<string>(), It.IsAny<RetryConfig>()))
                 .ThrowsAsync(new HttpRequestException("Provider unavailable"));
        using var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Invitation>(conversion.InvitationId));
        var (response, _) = await client.DELETEAsync<RevokeInvitationEndpoint, RevokeInvitationRequest, EmptyResponse>(
                                new() { Id = conversion.InvitationId });
        response.StatusCode.ShouldBe(HttpStatusCode.BadGateway);
        var unchanged = await GetAsync(candidate.Id);
        unchanged.ConcurrencyToken.ShouldBe(candidate.ConcurrencyToken);
        unchanged.InvitationId.ShouldBe(conversion.InvitationId);
        unchanged.ConversionStatus.ShouldBe(ConversionStatus.Completed);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Invitations.AsNoTracking().SingleAsync(i => i.Id == conversion.InvitationId))
                .Status.ShouldBe(InvitationStatus.Pending);
            (await db.CandidateOnboardings.AsNoTracking().SingleAsync(c => c.Id == candidate.Id))
                .Handoff.ShouldNotBeNull();
        });
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task DeleteInvitation_StopsDispatchAndAllowsFreshConversion(bool dispatched)
    {
        var (candidate, conversion) = await ConvertAsync(true);
        ProviderReady();
        var dispatchId = await DispatchId(candidate.Id);
        if (dispatched)
            await Worker().ProcessAsync(dispatchId, DefaultOrganizationId, default);

        ClerkMock.Setup(c => c.Invitations.RevokeAsync(It.IsAny<string>(), It.IsAny<RetryConfig>()))
                 .ReturnsAsync(new RevokeInvitationResponse());
        using var client = CreateIdempotentClient(await GetConcurrencyTokenAsync<Invitation>(conversion.InvitationId));
        var (response, _) = await client.DELETEAsync<RevokeInvitationEndpoint, RevokeInvitationRequest, EmptyResponse>(
                                new() { Id = conversion.InvitationId });
        response.StatusCode.ShouldBe(HttpStatusCode.NoContent);

        candidate = await GetAsync(candidate.Id);
        candidate.InvitationId.ShouldBeNull();
        candidate.ConvertedEmployeeId.ShouldBeNull();
        candidate.ConversionStatus.ShouldBe(ConversionStatus.None);
        candidate.Status.ShouldBe(CandidateStatus.DocumentsVerified);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Invitations.IgnoreQueryFilters().AsNoTracking()
                     .AnyAsync(i => i.Id == conversion.InvitationId)).ShouldBeFalse();
            var dispatch = await db.OnboardingDispatches.AsNoTracking().SingleAsync(d => d.Id == dispatchId);
            dispatch.CompletedAt.ShouldNotBeNull();
            (await db.CandidateOnboardings.AsNoTracking().SingleAsync(c => c.Id == candidate.Id)).Handoff
                .ShouldBeNull();
        });

        // A queued worker must not recreate the removed provider invitation.
        ClerkMock.Invocations.Clear();
        await Worker().ProcessAsync(dispatchId, DefaultOrganizationId, default);
        ClerkMock.Verify(
            c => c.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()),
            Times.Never);
        using var scope = App.Services.CreateScope();
        var staleAcceptance = await scope.ServiceProvider.GetRequiredService<ClerkUserProvisioningService>()
                                         .ProvisionAsync(
                                             new()
                                             {
                                                 Id = $"deleted_invitation_{TestExecutionId}",
                                                 PrimaryEmailAddressId = "primary",
                                                 PublicMetadata = new()
                                                     { ["seyal_invitation_id"] = conversion.InvitationId.ToString() },
                                                 EmailAddresses =
                                                 [
                                                     new()
                                                     {
                                                         Id = "primary", EmailAddress = candidate.Email,
                                                         Verification = new() { Status = "verified" }
                                                     }
                                                 ]
                                             },
                                             default);
        staleAcceptance.Status.ShouldBe(IdentityBootstrapStatus.InvitationUnavailable);
        staleAcceptance.EmployeeId.ShouldBeNull();

        var retry = await PostAsync<ConversionResponse>(
                        $"candidates/{candidate.Id}/convert",
                        new { },
                        candidate.ConcurrencyToken,
                        status: HttpStatusCode.Accepted);
        retry.InvitationId.ShouldNotBe(conversion.InvitationId);
        (await ExecuteDbContextAsync(db => db.Invitations.AsNoTracking().CountAsync())).ShouldBe(1);
    }

    [Fact]
    public async Task ConversionReservesInvitation_AcceptanceTransfersDataExactlyOnce_DespiteLaterRules()
    {
        var (c, conversion) = await ConvertAsync(true);
        c.ConversionStatus.ShouldBe(ConversionStatus.Pending);
        c.ConvertedEmployeeId.ShouldBeNull();
        (await ExecuteDbContextAsync(db => db.Employees.CountAsync())).ShouldBe(1); // The existing HR employee only.
        ProviderReady();
        var dispatch = await DispatchId(c.Id);
        await Worker().ProcessAsync(dispatch, DefaultOrganizationId, default);
        c = await GetAsync(c.Id);
        c.Status.ShouldBe(CandidateStatus.Onboarded);
        c.OnboardedAt.ShouldNotBeNull();
        c.ConvertedEmployeeId.ShouldBeNull();
        await RequirementAsync(); // New mandatory rules cannot block the frozen handoff.
        using var scope = App.Services.CreateScope();
        var provisioning = scope.ServiceProvider.GetRequiredService<ClerkUserProvisioningService>();
        var data = new ClerkWebhookData
        {
            Id = "candidate_" + TestExecutionId, PrimaryEmailAddressId = "primary", FirstName = "Provider",
            LastName = "Ignored",
            PublicMetadata = new() { ["seyal_invitation_id"] = conversion.InvitationId.ToString() },
            EmailAddresses =
                [new() { Id = "primary", EmailAddress = c.Email, Verification = new() { Status = "verified" } }]
        };
        var first = await provisioning.ProvisionAsync(data, default);
        first.Status.ShouldBe(IdentityBootstrapStatus.Ready);
        var second = await provisioning.ProvisionAsync(data, default);
        second.EmployeeId.ShouldBe(first.EmployeeId);
        await ExecuteDbContextAsync(async db =>
        {
            var employee = await db.Employees.Include(x => x.BankDetails).Include(x => x.Contact)
                                   .Include(x => x.Address).Include(x => x.Salaries).ThenInclude(x => x.Earnings)
                                   .SingleAsync(x => x.Id == first.EmployeeId);
            employee.DateOfBirth.ShouldBe(CompleteDetails().DateOfBirth);
            employee.EmergencyContactName.ShouldBe("Parent");
            employee.Contact!.Phone.ShouldBe(c.Phone);
            employee.Address!.City.ShouldBe("Chennai");
            employee.BankDetails.Single().AccountNumber.ShouldBe("123456789012");
            employee.BankDetails.Single().EffectiveFrom.ShouldBe(c.ProposedJoiningDate);
            employee.Salaries.Single().AnnualCtc.ShouldBe(1200000);
            employee.Salaries.Single().Earnings.Single().Value.ShouldBe(100000);
            var transferredFile = await db.Files.SingleAsync(x => x.Id == c.Documents.Single().FileId);
            transferredFile.EmployeeId.ShouldBe(employee.Id);
            transferredFile.RequirementId.ShouldBe(c.Requirements.Single().Requirement.Id);
            transferredFile.RequirementName.ShouldBe(c.Requirements.Single().Requirement.Name);
            (await db.CandidateOnboardings.SingleAsync(x => x.Id == c.Id)).ConvertedEmployeeId.ShouldBe(employee.Id);
        });
        await Worker().ProcessAsync(dispatch, DefaultOrganizationId, default);
        ClerkMock.Verify(
            x => x.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()),
            Times.Once);
    }

    [Fact]
    public async Task ProviderFailure_RetainsSeatAndFrozenData_ThenReconcilesWithoutCreatingDuplicate()
    {
        var (c, conversion) = await ConvertAsync(true);
        var document = c.Documents.Single();

        async Task AssertConversionLocksAsync()
        {
            c.Status.ShouldBe(CandidateStatus.DocumentsVerified);
            c.MandatoryDocumentsVerified.ShouldBeTrue();
            using var joiningClient = CreateIdempotentClient(c.ConcurrencyToken);
            var joining = await joiningClient.PostAsJsonAsync(
                              $"/api/v1/onboarding/candidates/{c.Id}/send-joining-letter",
                              new { });
            joining.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            using var joiningProblem = JsonDocument.Parse(await joining.Content.ReadAsStringAsync());
            joiningProblem.RootElement.GetProperty("detail").GetString().ShouldBe(
                "Joining letters cannot be sent after conversion has started; inspect the existing invitation dispatch.");

            using var reviewClient = CreateIdempotentClient(c.ConcurrencyToken);
            var review = await reviewClient.PostAsJsonAsync(
                             $"/api/v1/onboarding/candidates/{c.Id}/documents/{document.Id}/review",
                             new { Status = "Rejected", Note = "Attempt to change frozen document" });
            review.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            using var reviewProblem = JsonDocument.Parse(await review.Content.ReadAsStringAsync());
            reviewProblem.RootElement.GetProperty("detail").GetString().ShouldBe(
                "Candidate documents are frozen because conversion has started; inspect the existing invitation dispatch.");

            var current = await GetAsync(c.Id);
            current.ConcurrencyToken.ShouldBe(c.ConcurrencyToken);
            current.Documents.Single().Status.ShouldBe(CandidateDocumentStatus.Verified);
            current.JoiningLetterSentAt.ShouldBeNull();
            await ExecuteDbContextAsync(async db =>
            {
                var frozen = await db.CandidateOnboardings.AsNoTracking().SingleAsync(x => x.Id == c.Id);
                frozen.Handoff!.VerifiedFileIds.ShouldContain(document.FileId);
                (await db.OnboardingDispatches.AsNoTracking().CountAsync(x
                     => x.CandidateOnboardingId == c.Id && x.Kind == OnboardingDispatchKind.Joining)).ShouldBe(0);
            });
        }

        await AssertConversionLocksAsync();
        ProviderReady();
        ClerkMock
            .Setup(x => x.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()))
            .ThrowsAsync(new HttpRequestException("sensitive provider content"));
        var dispatch = await DispatchId(c.Id);
        await Worker().ProcessAsync(dispatch, DefaultOrganizationId, default);
        c = await GetAsync(c.Id);
        c.ConversionStatus.ShouldBe(ConversionStatus.Failed);
        await AssertConversionLocksAsync();
        c.Dispatches.Single(x => x.Id == dispatch).LastError.ShouldBe(nameof(HttpRequestException));
        var stored =
            await ExecuteDbContextAsync(db => db.Invitations.SingleAsync(x => x.Id == conversion.InvitationId));
        stored.Status.ShouldBe(InvitationStatus.Pending);
        ClerkMock.Setup(x => x.Invitations.ListAsync(It.IsAny<ListInvitationsRequest>(), It.IsAny<RetryConfig>()))
                 .ReturnsAsync(
                     new ListInvitationsResponse
                     {
                         InvitationList =
                         [
                             new()
                             {
                                 Id = "provider-existing", EmailAddress = c.Email,
                                 PublicMetadata = new() { ["seyal_invitation_id"] = conversion.InvitationId.ToString() }
                             }
                         ]
                     });
        await ExecuteDbContextAsync(async db =>
        {
            var row = await db.OnboardingDispatches.SingleAsync(x => x.Id == dispatch);
            row.NextAttemptAt = DateTime.UtcNow.AddDays(-1);
            await db.SaveChangesAsync();
        });
        await Worker().ProcessAsync(dispatch, DefaultOrganizationId, default);
        (await GetAsync(c.Id)).ConversionStatus.ShouldBe(ConversionStatus.Completed);
        ClerkMock.Verify(
            x => x.Invitations.CreateAsync(It.IsAny<CreateInvitationRequestBody>(), It.IsAny<RetryConfig>()),
            Times.Once);
    }

    [Fact]
    public async Task DuplicateConversion_DoesNotReserveAnotherSeat()
    {
        var (c, _) = await ConvertAsync();
        using var client = CreateIdempotentClient(c.ConcurrencyToken);
        (await client.PostAsJsonAsync($"/api/v1/onboarding/candidates/{c.Id}/convert", new { })).StatusCode.ShouldBe(
            HttpStatusCode.Conflict);
        (await ExecuteDbContextAsync(db => db.Invitations.CountAsync())).ShouldBe(1);
    }
}