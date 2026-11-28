using System.Net;
using Clerk.BackendAPI.Models.Operations;
using Clerk.BackendAPI.Utils.Retries;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Moq;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.Infrastructure.Authentication;
using Seyal.IntegrationTests.Setup;
using Shouldly;
using Xunit;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.PreOnboarding;

public class PayrollIndependentOnboardingTests(SeyalAppFixture app) : PreOnboardingTestBase(app)
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task CompleteLifecycle_DoesNotRequirePreconfiguredPayroll(bool manual)
    {
        var input = await CandidateInputAsync();
        input.SalaryComponents = [];

        if (manual)
        {
            input.AdditionalSalaryLines =
                [new(null, "Offered pay", "Earning", ComponentValueType.FlatAmount, 0, 100000, 0)];
        }
        await ExecuteDbContextAsync(async db =>
        {
            await db.EarningComponents.ExecuteDeleteAsync();
            await db.SaveChangesAsync();
        });
        var requirement = await RequirementAsync();
        var c = await PostAsync<CandidateDetailResponse>("candidates", input, status: HttpStatusCode.Created);
        if (!manual)
            c.SalaryBreakdown.MonthlyGross.ShouldBeNull();
        c = await ActionAsync(c, "send-offer");
        c = await ActionAsync(c, "accept-offer");
        var link = await PostAsync<PortalLinkResponse>(
                       $"candidates/{c.Id}/portal-link",
                       new { SendEmail = false },
                       c.ConcurrencyToken);
        var token = Uri.UnescapeDataString(new Uri(link.Url).Query[7..]);
        c = await GetAsync(c.Id);
        c = await DetailsAsync(c, token);
        c = await UploadAsync(c, token, requirement);
        c = await PostAsync<CandidateDetailResponse>("portal/submit", new { }, c.ConcurrencyToken, token);
        c = await ActionAsync(c, $"documents/{c.Documents.Single().Id}/review", new { Status = "Verified" });
        c = await ActionAsync(c, "send-joining-letter");
        var conversion = await PostAsync<ConversionResponse>(
                             $"candidates/{c.Id}/convert",
                             new { },
                             c.ConcurrencyToken,
                             status: HttpStatusCode.Accepted);
        ClerkMock.Setup(x => x.Invitations.ListAsync(It.IsAny<ListInvitationsRequest>(), It.IsAny<RetryConfig>()))
                 .ReturnsAsync(new ListInvitationsResponse { InvitationList = [] });
        MockInvitation();
        var dispatch = await ExecuteDbContextAsync(db
                           => db.OnboardingDispatches
                                .Where(x => x.CandidateOnboardingId == c.Id &&
                                            x.Kind == OnboardingDispatchKind.ClerkInvitation).Select(x => x.Id)
                                .SingleAsync());
        var worker = new OnboardingDispatchJob(
            App.Services.GetRequiredService<IServiceScopeFactory>(),
            App.Services.GetRequiredService<TimeProvider>(),
            NullLogger<OnboardingDispatchJob>.Instance);
        await worker.ProcessAsync(dispatch, DefaultOrganizationId, default);
        using var scope = App.Services.CreateScope();
        var provisioning = scope.ServiceProvider.GetRequiredService<ClerkUserProvisioningService>();
        var data = new ClerkWebhookData
        {
            Id = "hr-only_" + TestExecutionId, PrimaryEmailAddressId = "primary",
            PublicMetadata = new() { ["seyal_invitation_id"] = conversion.InvitationId.ToString() },
            EmailAddresses =
                [new() { Id = "primary", EmailAddress = c.Email, Verification = new() { Status = "verified" } }]
        };
        var result = await provisioning.ProvisionAsync(data, default);
        result.Status.ShouldBe(IdentityBootstrapStatus.Ready);
        (await provisioning.ProvisionAsync(data, default)).EmployeeId.ShouldBe(result.EmployeeId);
        await ExecuteDbContextAsync(async db =>
        {
            (await db.Salaries.CountAsync()).ShouldBe(0);
            (await db.BankDetails.SingleAsync(x => x.EmployeeId == result.EmployeeId)).BankName.ShouldBe(
                CompleteDetails().BankName);
            (await db.Files.SingleAsync(x => x.Id == c.Documents.Single().FileId)).EmployeeId.ShouldBe(
                result.EmployeeId);
            (await db.CandidateOnboardings.SingleAsync(x => x.Id == c.Id)).ConvertedEmployeeId.ShouldBe(
                result.EmployeeId);
        });
    }
}