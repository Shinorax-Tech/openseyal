using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using Seyal.Domain.Entities.Onboarding;
using Seyal.Domain.Entities.Payroll;
using Seyal.Domain.Enums;
using Seyal.Features.CoreHR.PreOnboarding;
using Seyal.IntegrationTests.Endpoints.CoreHR.Invitations;
using Seyal.IntegrationTests.Setup;
using Shouldly;

namespace Seyal.IntegrationTests.Endpoints.CoreHR.PreOnboarding;

public abstract class PreOnboardingTestBase(SeyalAppFixture app) : OnboardingTestBase(app)
{
    protected static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
        { Converters = { new JsonStringEnumConverter() } };

    protected async Task<CandidateInput> CandidateInputAsync()
    {
        var assignment = await RequestAsync();
        var earning = await ExecuteDbContextAsync(async db =>
        {
            var e = new EarningComponent
            {
                OrganizationId = DefaultOrganizationId, DisplayName = "Basic " + Guid.NewGuid(),
                EarningType = EarningType.Basic,
                ValueType = ComponentValueType.FlatAmount, IsIncludedInCtc = true, Status = ComponentStatus.Active
            };
            db.EarningComponents.Add(e);
            db.OnboardingTemplates.AddRange(
                new OnboardingTemplate
                {
                    OrganizationId = DefaultOrganizationId, Name = "Offer", Type = OnboardingTemplateType.OfferLetter,
                    SubjectTemplate = "Offer for {{ Candidate.Name }}",
                    BodyTemplate =
                        "<p>{{ Candidate.Name }}</p>{{ SalaryTable }}<a href=\"{{ MagicPortalUrl }}\">Portal</a>",
                    IsDefault = true
                },
                new OnboardingTemplate
                {
                    OrganizationId = DefaultOrganizationId, Name = "Joining",
                    Type = OnboardingTemplateType.JoiningLetter,
                    SubjectTemplate = "Welcome {{ Candidate.FirstName }}",
                    BodyTemplate = "<p>Join on {{ Offer.JoiningDate }}</p>", IsDefault = true
                });
            await db.SaveChangesAsync();

            return e.Id;
        });

        return new()
        {
            FirstName = "Jane", LastName = "Doe", Email = assignment.Email, Phone = "+919876543210",
            InitialAssignment = assignment.InitialAssignment,
            ProposedJoiningDate = assignment.JoinedAt, OfferedAnnualCtc = 1200000,
            RoleAssignments = assignment.RoleAssignments.Select(x => new CandidateRole(
                x.RoleId,
                x.BranchId,
                x.DepartmentId,
                x.DirectReportsOnly)).ToList(),
            Supervisors = assignment.Supervisors.Select(x => new CandidateSupervisor(x.SupervisorId, x.Type)).ToList(),
            SalaryComponents = [new(earning, PayslipLineItemType.Earning, ComponentValueType.FlatAmount, 100000)]
        };
    }

    protected async Task<CandidateDetailResponse> DraftAsync()
        => await PostAsync<CandidateDetailResponse>(
               "candidates",
               await CandidateInputAsync(),
               status: HttpStatusCode.Created);

    protected async Task<T> PostAsync<T>(string route,
                                         object body,
                                         string? version = null,
                                         string? token = null,
                                         HttpStatusCode status = HttpStatusCode.OK)
    {
        using var client = CreateIdempotentClient(version);
        if (token != null)
            client.DefaultRequestHeaders.Add("X-Candidate-Token", token);
        var response = await client.PostAsJsonAsync("/api/v1/onboarding/" + route, body, Json);
        response.StatusCode.ShouldBe(status, await response.Content.ReadAsStringAsync());

        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    protected async Task<CandidateDetailResponse> ActionAsync(CandidateDetailResponse c,
                                                              string action,
                                                              object? body = null)
        => await PostAsync<CandidateDetailResponse>($"candidates/{c.Id}/{action}", body ?? new { }, c.ConcurrencyToken);

    protected async Task<CandidateDetailResponse> GetAsync(Guid id)
    {
        using var client = CreateClient();
        var response = await client.GetAsync($"/api/v1/onboarding/candidates/{id}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());

        return (await response.Content.ReadFromJsonAsync<CandidateDetailResponse>(Json))!;
    }

    protected async Task<(CandidateDetailResponse Candidate, string Token)> OpenAsync(bool accept = true)
    {
        var c = await DraftAsync();
        c = await ActionAsync(c, "send-offer");
        if (accept)
            c = await ActionAsync(c, "accept-offer");
        var link = await PostAsync<PortalLinkResponse>(
                       $"candidates/{c.Id}/portal-link/refresh",
                       new { SendEmail = false },
                       c.ConcurrencyToken);

        return (await GetAsync(c.Id), Uri.UnescapeDataString(new Uri(link.Url).Query[7..]));
    }

    protected async Task<Guid> RequirementAsync(bool mandatory = true, Guid? branch = null)
        => (await PostAsync<RequirementResponse>(
                "document-requirements",
                new RequirementInput
                    { Name = "Photo ID " + Guid.NewGuid(), IsMandatory = mandatory, BranchId = branch },
                status: HttpStatusCode.Created)).Id;

    protected static CandidateDetails CompleteDetails()
        => new()
        {
            DateOfBirth = new(1990, 5, 10), Gender = "Female", MaritalStatus = "Single",
            EmergencyContactName = "Parent", EmergencyContactPhone = "9876543210",
            Street = "10 Main Street", City = "Chennai", State = "Tamil Nadu", PostalCode = "600001", Country = "India",
            BankName = "Example Bank",
            AccountNumber = "123456789012", BankRoutingCode = "EXAM0000001", NationalTaxId = "ABCDE1234F"
        };

    protected async Task<CandidateDetailResponse> DetailsAsync(CandidateDetailResponse c, string token)
        => await PostAsync<CandidateDetailResponse>(
               "portal/details",
               new { Details = CompleteDetails() },
               c.ConcurrencyToken,
               token);

    protected async Task<CandidateDetailResponse> UploadAsync(CandidateDetailResponse c,
                                                              string token,
                                                              Guid requirement,
                                                              byte[]? bytes = null,
                                                              HttpStatusCode expected = HttpStatusCode.OK)
    {
        using var client = CreateIdempotentClient(c.ConcurrencyToken);
        client.DefaultRequestHeaders.Add("X-Candidate-Token", token);
        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(requirement.ToString()), "RequirementId");
        var file = new ByteArrayContent(bytes ?? "%PDF-1.7 test document"u8.ToArray());
        file.Headers.ContentType = new("application/pdf");
        form.Add(file, "File", "proof.pdf");
        var response = await client.PostAsync("/api/v1/onboarding/portal/documents", form);
        response.StatusCode.ShouldBe(expected, await response.Content.ReadAsStringAsync());

        return expected == HttpStatusCode.OK
                   ? (await response.Content.ReadFromJsonAsync<CandidateDetailResponse>(Json))!
                   : c;
    }
}