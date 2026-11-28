using Seyal.Domain.Common;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.PreOnboarding;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Domain.Services.PreOnboarding;

public class OnboardingLetterTests
{
    [Fact]
    public async Task CandidateValuesAreEscaped_SalaryTableRendersAsHtml()
    {
        var result = await OnboardingLetterService.RenderSourceAsync(
                         "Offer",
                         "<p>{{ Candidate.Name }}</p>{{ SalaryTable }}",
                         new()
                         {
                             ["Candidate"] = new Dictionary<string, object> { ["Name"] = "<script>alert(1)</script>" }
                         },
                         new()
                         {
                             AnnualCtc = 1200000,
                             Lines =
                             [
                                 new(
                                     null,
                                     "Basic <x>",
                                     "Earning",
                                     ComponentValueType.FlatAmount,
                                     100000,
                                     100000,
                                     1200000)
                             ]
                         },
                         default);
        result.Body.ShouldContain("&lt;script&gt;");
        result.Body.ShouldNotContain("<script>");
        result.Body.ShouldContain("<table");
        result.Body.ShouldContain("Basic &lt;x&gt;");
    }

    [Theory, InlineData("{% if %}"), InlineData("{% for i in (1..100000) %}{{ i }}{% endfor %}")]
    public async Task InvalidOrExcessiveTemplates_AreRejected(string body)
        => await Should.ThrowAsync<ApiException>(()
               => OnboardingLetterService.RenderSourceAsync("Offer", body, new(), new(), default));

    [Fact]
    public async Task OversizedOutput_IsRejectedRatherThanTruncated()
        => await Should.ThrowAsync<ApiException>(() => OnboardingLetterService.RenderSourceAsync(
               "Offer",
               "{{ Text }}{{ Text }}",
               new() { ["Text"] = new string('a', 60000) },
               new(),
               default));
}