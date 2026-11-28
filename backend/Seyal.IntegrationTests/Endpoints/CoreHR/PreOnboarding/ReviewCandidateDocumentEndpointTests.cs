using System.Net;
using Microsoft.EntityFrameworkCore;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.PreOnboarding;

public class ReviewCandidateDocumentEndpointTests(SeyalAppFixture app) : PreOnboardingTestBase(app)
{
    [Fact]
    public async Task Rejection_Reupload_Verification_JoiningLetter()
    {
        var requirement = await RequirementAsync();
        var (c, token) = await OpenAsync();
        c = await DetailsAsync(c, token);
        c = await UploadAsync(c, token, requirement);
        c = await PostAsync<CandidateDetailResponse>("portal/submit", new { }, c.ConcurrencyToken, token);
        c.Status.ShouldBe(CandidateStatus.DetailsSubmitted);
        var original = c.Documents.Single();
        c = await ActionAsync(
                c,
                $"documents/{original.Id}/review",
                new { Status = "Rejected", Note = "Please upload a legible scan" });
        c.Documents.Single().RejectionReason.ShouldBe("Please upload a legible scan");
        c = await UploadAsync(c, token, requirement);
        c.Documents.Count.ShouldBe(2);
        c.Documents.Single(x => x.IsCurrent).Status.ShouldBe(CandidateDocumentStatus.Pending);
        c = await ActionAsync(
                c,
                $"documents/{c.Documents.Single(x => x.IsCurrent).Id}/review",
                new { Status = "Verified" });
        c.Status.ShouldBe(CandidateStatus.DocumentsVerified);
        c = await ActionAsync(c, "send-joining-letter");
        c.Status.ShouldBe(CandidateStatus.JoiningLetterSent);
        c.JoiningLetterSentAt.ShouldNotBeNull();
        (await ExecuteDbContextAsync(db
             => db.Files.Where(x => x.Id == original.FileId).Select(x => x.UploadedById).SingleAsync())).ShouldBeNull();
    }

    [Fact]
    public async Task LiveRequirements_InvalidateReadiness_AndNewUploadsRestoreIt()
    {
        var (c, token) = await OpenAsync();
        c = await DetailsAsync(c, token);
        c = await PostAsync<CandidateDetailResponse>("portal/submit", new { }, c.ConcurrencyToken, token);
        c.Status.ShouldBe(CandidateStatus.DocumentsVerified);
        var requirement = await RequirementAsync();
        c = await GetAsync(c.Id);
        c.Status.ShouldBe(CandidateStatus.UnderReview);
        c.CanEditDetails.ShouldBeTrue();
        using var client = CreateIdempotentClient(c.ConcurrencyToken);
        (await client.PostAsJsonAsync($"/api/v1/onboarding/candidates/{c.Id}/convert", new { })).StatusCode.ShouldBe(
            HttpStatusCode.Conflict);
        c = await UploadAsync(c, token, requirement);
        c = await ActionAsync(c, $"documents/{c.Documents.Single().Id}/review", new { Status = "Verified" });
        c.Status.ShouldBe(CandidateStatus.DocumentsVerified);
    }

    [Fact]
    public async Task RejectionNeedsNote_AndReviewNeedsSubmission()
    {
        var requirement = await RequirementAsync();
        var (c, token) = await OpenAsync();
        c = await UploadAsync(c, token, requirement);
        using var before = CreateIdempotentClient(c.ConcurrencyToken);
        (await before.PostAsJsonAsync(
             $"/api/v1/onboarding/candidates/{c.Id}/documents/{c.Documents.Single().Id}/review",
             new { Status = "Verified" })).StatusCode.ShouldBe(HttpStatusCode.Conflict);
        c = await DetailsAsync(c, token);
        c = await PostAsync<CandidateDetailResponse>("portal/submit", new { }, c.ConcurrencyToken, token);
        using var after = CreateIdempotentClient(c.ConcurrencyToken);
        (await after.PostAsJsonAsync(
             $"/api/v1/onboarding/candidates/{c.Id}/documents/{c.Documents.Single().Id}/review",
             new { Status = "Rejected" })).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task OptionalRejectedDocument_CanBeReuploadedWithoutBlockingMandatoryReadiness()
    {
        var requirement = await RequirementAsync(false);
        var (c, token) = await OpenAsync();
        c = await DetailsAsync(c, token);
        c = await UploadAsync(c, token, requirement);
        c = await PostAsync<CandidateDetailResponse>("portal/submit", new { }, c.ConcurrencyToken, token);
        c.Status.ShouldBe(CandidateStatus.DocumentsVerified);
        c = await ActionAsync(
                c,
                $"documents/{c.Documents.Single().Id}/review",
                new { Status = "Rejected", Note = "Please replace" });
        c.MandatoryDocumentsVerified.ShouldBeTrue();
        c.Requirements.Single().CanUpload.ShouldBeTrue();
        c = await UploadAsync(c, token, requirement);
        c.Documents.Single(x => x.IsCurrent).Status.ShouldBe(CandidateDocumentStatus.Pending);
        c.MandatoryDocumentsVerified.ShouldBeTrue();
    }
}